using booking.Common;
using booking.Services.Photos;
using SkiaSharp;

namespace booking.UnitTests
{
    public class ImageProcessorTests
    {
        private static CancellationToken Ct => TestContext.Current.CancellationToken;

        private static Task<Result<ProcessedPhoto>> Process(ImageProcessor processor, byte[] file) =>
            processor.ProcessAsync(new MemoryStream(file), file.Length, Ct);

        // A landscape picture with a red top-left quarter and a lime top-right quarter.
        private static byte[] Jpeg(int width = 800, int height = 600, byte? orientation = null)
        {
            using var bitmap = new SKBitmap(width, height);
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.White);
                using var red = new SKPaint { Color = SKColors.Red };
                using var lime = new SKPaint { Color = SKColors.Lime };
                canvas.DrawRect(0, 0, width / 2f, height / 2f, red);
                canvas.DrawRect(width / 2f, 0, width / 2f, height / 2f, lime);
            }

            using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 95);
            var jpeg = encoded.ToArray();
            return orientation is null ? jpeg : WithExif(jpeg, orientation.Value);
        }

        // Inserts an EXIF block with the orientation flag right after the start-of-image marker.
        private static byte[] WithExif(byte[] jpeg, byte orientation)
        {
            byte[] exif =
            [
                0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
                (byte)'I', (byte)'I', 0x2A, 0, 8, 0, 0, 0,
                1, 0,
                0x12, 0x01, 3, 0, 1, 0, 0, 0, orientation, 0, 0, 0,
                0, 0, 0, 0
            ];
            return [.. jpeg.Take(2), .. exif, .. jpeg.Skip(2)];
        }

        private static string Corner(SKBitmap picture, string corner)
        {
            var x = corner[1] == 'L' ? picture.Width / 8 : picture.Width * 7 / 8;
            var y = corner[0] == 'T' ? picture.Height / 8 : picture.Height * 7 / 8;
            var color = picture.GetPixel(x, y);
            return (color.Red > 200, color.Green > 200, color.Blue > 200) switch
            {
                (true, false, false) => "red",
                (false, true, false) => "lime",
                (true, true, true) => "white",
                _ => color.ToString()
            };
        }

        [Theory]
        // Orientation flag, then where the stored top-left and top-right quarters belong (EXIF specification).
        [InlineData(1, "TL", "TR", false)]
        [InlineData(2, "TR", "TL", false)]
        [InlineData(3, "BR", "BL", false)]
        [InlineData(4, "BL", "BR", false)]
        [InlineData(5, "TL", "BL", true)]
        [InlineData(6, "TR", "BR", true)]
        [InlineData(7, "BR", "TR", true)]
        [InlineData(8, "BL", "TL", true)]
        public async Task The_picture_is_turned_the_way_the_camera_held_it(
            byte orientation, string red, string lime, bool turned)
        {
            using var processor = new ImageProcessor();

            var result = await Process(processor, Jpeg(orientation: orientation));

            Assert.True(result.IsSuccess);
            using var large = SKBitmap.Decode(result.Value!.Large);
            Assert.Equal(turned ? (600, 800) : (800, 600), (large.Width, large.Height));
            Assert.Equal((large.Width, large.Height), (result.Value.Width, result.Value.Height));
            Assert.Equal("red", Corner(large, red));
            Assert.Equal("lime", Corner(large, lime));
        }

        [Fact]
        public async Task A_big_picture_is_scaled_down_into_two_webp_files_without_metadata()
        {
            using var processor = new ImageProcessor();

            var result = await Process(processor, Jpeg(3200, 2400, orientation: 1));

            Assert.True(result.IsSuccess);
            using var large = SKBitmap.Decode(result.Value!.Large);
            using var thumbnail = SKBitmap.Decode(result.Value.Thumbnail);
            Assert.Equal((1600, 1200), (large.Width, large.Height));
            Assert.Equal((480, 360), (thumbnail.Width, thumbnail.Height));
            foreach (var file in new[] { result.Value.Large, result.Value.Thumbnail })
            {
                Assert.Equal("WEBP"u8.ToArray(), file[8..12]);
                Assert.Equal(-1, file.AsSpan().IndexOf("Exif"u8));
            }
        }

        [Theory]
        [InlineData(599, 500)]
        [InlineData(600, 399)]
        public async Task A_too_small_picture_is_refused(int width, int height)
        {
            using var processor = new ImageProcessor();

            var result = await Process(processor, Jpeg(width, height));

            Assert.False(result.IsSuccess);
        }

        [Fact]
        public async Task A_file_that_is_not_an_allowed_image_is_refused()
        {
            using var processor = new ImageProcessor();
            byte[] gif = "GIF89a"u8.ToArray();

            Assert.False((await Process(processor, "<svg/>"u8.ToArray())).IsSuccess);
            Assert.False((await Process(processor, gif)).IsSuccess);
            Assert.False((await Process(processor, [])).IsSuccess);
        }

        [Fact]
        public async Task A_cut_off_picture_is_refused()
        {
            using var processor = new ImageProcessor();
            var jpeg = Jpeg();

            var result = await Process(processor, jpeg[..(jpeg.Length / 2)]);

            Assert.False(result.IsSuccess);
        }

        [Fact]
        public async Task A_small_file_that_claims_an_enormous_picture_is_refused_before_decoding()
        {
            using var processor = new ImageProcessor();
            var png = PngClaiming(20_000, 20_000);

            var result = await Process(processor, png);

            Assert.False(result.IsSuccess);
            Assert.Contains("megapixels", result.Error!.Message);
        }

        // A PNG header that claims the given size; the pixels behind it do not matter.
        private static byte[] PngClaiming(int width, int height)
        {
            using var bitmap = new SKBitmap(800, 600);
            using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            var png = encoded.ToArray();
            // The size is in the IHDR chunk: bytes 16-23, followed by a checksum over bytes 12-28.
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), width);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), height);
            System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(png.AsSpan(29), Crc32(png.AsSpan(12, 17)));
            return png;
        }

        [Fact]
        public async Task A_png_too_big_to_hold_in_memory_is_refused()
        {
            using var processor = new ImageProcessor();

            var result = await Process(processor, PngClaiming(6000, 5000));

            Assert.False(result.IsSuccess);
            Assert.Contains("PNG", result.Error!.Message);
        }

        [Fact]
        public async Task A_request_that_cannot_get_a_turn_in_time_is_told_to_try_later()
        {
            using var processor = new ImageProcessor(TimeSpan.FromMilliseconds(100));
            var release = new TaskCompletionSource();
            var busy = Enumerable.Range(0, 2)
                .Select(_ => processor.ProcessAsync(new BlockedStream(release.Task), 10, Ct))
                .ToList();

            var third = await Process(processor, Jpeg());
            release.SetResult();
            await Task.WhenAll(busy);

            Assert.Equal(ErrorType.Unavailable, third.Error!.Type);
            Assert.True((await Process(processor, Jpeg())).IsSuccess);
        }

        // Holds its reader until released, the way a slow upload would.
        private sealed class BlockedStream(Task release) : MemoryStream(new byte[10])
        {
            public override async ValueTask<int> ReadAsync(
                Memory<byte> buffer, CancellationToken cancellationToken = default)
            {
                await release;
                return await base.ReadAsync(buffer, cancellationToken);
            }
        }

        private static uint Crc32(ReadOnlySpan<byte> data)
        {
            var crc = uint.MaxValue;
            foreach (var value in data)
            {
                crc ^= value;
                for (var bit = 0; bit < 8; bit++)
                {
                    crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
                }
            }

            return ~crc;
        }
    }
}
