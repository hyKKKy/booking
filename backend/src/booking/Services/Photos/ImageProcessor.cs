using booking.Common;
using SkiaSharp;

namespace booking.Services.Photos
{
    public sealed record ProcessedPhoto(byte[] Large, byte[] Thumbnail, int Width, int Height);

    // Turns an uploaded file into the two images that are stored. Nothing of the original is kept:
    // the pixels are decoded and encoded again, so metadata (such as GPS position) and anything
    // hidden in the file is gone.
    public sealed class ImageProcessor : IDisposable
    {
        public const string ContentType = "image/webp";
        private const int Quality = 82;

        // A decoded picture takes four bytes per pixel, so only a few are worked on at once.
        private readonly SemaphoreSlim _gate = new(2);

        public async Task<Result<ProcessedPhoto>> ProcessAsync(byte[] file, CancellationToken cancellationToken)
        {
            await _gate.WaitAsync(cancellationToken);
            try
            {
                return Process(file);
            }
            finally
            {
                _gate.Release();
            }
        }

        public void Dispose() => _gate.Dispose();

        private static Result<ProcessedPhoto> Process(byte[] file)
        {
            using var data = SKData.CreateCopy(file);
            using var codec = SKCodec.Create(data);
            // The format is read from the content; the file name and Content-Type are not trusted.
            if (codec is null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg
                or SKEncodedImageFormat.Png or SKEncodedImageFormat.Webp))
            {
                return Invalid("The file must be a JPEG, PNG or WebP image.");
            }

            var (width, height) = (codec.Info.Width, codec.Info.Height);
            if ((long)width * height > PhotoLimits.PixelsMax)
            {
                return Invalid($"The image must not be larger than {PhotoLimits.PixelsMax / 1_000_000} megapixels.");
            }

            if (Math.Max(width, height) < PhotoLimits.LongSideMin || Math.Min(width, height) < PhotoLimits.ShortSideMin)
            {
                return Invalid($"The image must be at least {PhotoLimits.LongSideMin} by {PhotoLimits.ShortSideMin} pixels.");
            }

            using var srgb = SKColorSpace.CreateSrgb();
            using var source = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb));
            if (codec.GetPixels(source.Info, source.GetPixels()) != SKCodecResult.Success)
            {
                return Invalid("The image is damaged or incomplete.");
            }

            var origin = codec.EncodedOrigin;
            var (large, largeWidth, largeHeight) = Encode(source, origin, PhotoLimits.LargeSide);
            var (thumbnail, _, _) = Encode(source, origin, PhotoLimits.ThumbnailSide);
            return Result<ProcessedPhoto>.Success(new ProcessedPhoto(large, thumbnail, largeWidth, largeHeight));
        }

        // Scales down to fit maxSide (never up) and turns the picture the way the camera held it,
        // because the orientation flag is lost with the rest of the metadata.
        private static (byte[] Content, int Width, int Height) Encode(SKBitmap source, SKEncodedOrigin origin, int maxSide)
        {
            var scale = Math.Min(1f, (float)maxSide / Math.Max(source.Width, source.Height));
            var width = Math.Max(1, (int)Math.Round(source.Width * scale));
            var height = Math.Max(1, (int)Math.Round(source.Height * scale));

            using var scaled = source.Resize(source.Info.WithSize(width, height), new SKSamplingOptions(SKCubicResampler.Mitchell))
                ?? throw new InvalidOperationException("The image could not be resized.");

            var turned = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
                or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
            var info = scaled.Info.WithSize(turned ? height : width, turned ? width : height);
            using var surface = SKSurface.Create(info)
                ?? throw new InvalidOperationException("The image could not be drawn.");
            surface.Canvas.SetMatrix(Upright(origin, width, height));
            surface.Canvas.DrawBitmap(scaled, 0, 0, SKSamplingOptions.Default);

            using var image = surface.Snapshot();
            using var encoded = image.Encode(SKEncodedImageFormat.Webp, Quality)
                ?? throw new InvalidOperationException("The image could not be encoded.");
            return (encoded.ToArray(), info.Width, info.Height);
        }

        // Maps stored pixels to their upright position; width and height are those of the stored picture.
        private static SKMatrix Upright(SKEncodedOrigin origin, int width, int height) => origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, height, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, height, -1, 0, width, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, width, 0, 0, 1),
            _ => SKMatrix.Identity
        };

        private static Result<ProcessedPhoto> Invalid(string message) =>
            Result<ProcessedPhoto>.Failure(ErrorType.Validation, message);
    }
}
