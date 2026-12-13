using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using booking.Common;
using booking.DTOs.Photos;
using booking.DTOs.Search;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace booking.IntegrationTests
{
    public class HotelPhotoTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private static readonly byte[] Picture = CreatePicture();

        private static byte[] CreatePicture()
        {
            using var bitmap = new SKBitmap(800, 600);
            bitmap.Erase(SKColors.SteelBlue);
            using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 80);
            return encoded.ToArray();
        }

        private static string Photos(Guid hotelId) => $"/api/hotels/{hotelId}/photos";

        private static Task<HttpResponseMessage> UploadAsync(HttpClient client, Guid hotelId, byte[]? file = null)
        {
            var content = new ByteArrayContent(file ?? Picture);
            content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            var form = new MultipartFormDataContent { { content, "file", "photo.jpg" } };
            return client.PostAsync(Photos(hotelId), form, Ct);
        }

        private static async Task<HotelPhotoDto> UploadOkAsync(HttpClient client, Guid hotelId)
        {
            var response = await UploadAsync(client, hotelId);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<HotelPhotoDto>(Ct))!;
        }

        private async Task<List<Guid>> ListAsync(HttpClient client, Guid hotelId) =>
            (await client.GetFromJsonAsync<List<HotelPhotoDto>>(Photos(hotelId), Ct))!.Select(p => p.Id).ToList();

        private async Task<(Guid HotelId, HttpClient Owner)> HotelWithOwnerAsync()
        {
            var hotelId = await Data.AddHotelAsync();
            var owner = await Data.AddUserAsync();
            await Data.AddMemberAsync(hotelId, owner);
            return (hotelId, Fixture.CreateClientFor(owner));
        }

        private async Task<HttpClient> AdminAsync() => Fixture.CreateClientFor(await Data.AddAdminAsync());

        private Task SeedAsync(Guid hotelId, int count) => Fixture.WithDbAsync(async context =>
        {
            context.HotelPhotos.AddRange(Enumerable.Range(0, count).Select(i => new HotelPhoto
            {
                HotelId = hotelId,
                Position = i,
                Width = 800,
                Height = 600,
                CreatedAt = Fixture.Time.GetUtcNow()
            }));
            await context.SaveChangesAsync(Ct);
        });

        [Fact]
        public async Task A_partners_photo_is_public_only_after_an_admin_approves_it()
        {
            var (hotelId, owner) = await HotelWithOwnerAsync();
            var anonymous = Fixture.CreateAnonymousClient();
            var admin = await AdminAsync();

            var photo = await UploadOkAsync(owner, hotelId);
            var file = $"{Photos(hotelId)}/{photo.Id}/large";

            Assert.Equal(PhotoStatus.Pending, photo.Status);
            Assert.Empty(await ListAsync(anonymous, hotelId));
            Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(file, Ct)).StatusCode);
            var own = await owner.GetAsync(file, Ct);
            Assert.Equal(HttpStatusCode.OK, own.StatusCode);
            Assert.True(own.Headers.CacheControl!.NoStore);

            var queue = await admin.GetFromJsonAsync<List<ModerationPhotoDto>>("/api/photos", Ct);
            Assert.Equal((photo.Id, "Test Hotel"), (Assert.Single(queue!).Id, queue![0].HotelName));

            var approve = await admin.PostAsync($"{Photos(hotelId)}/{photo.Id}/approve", null, Ct);
            var again = await admin.PostAsync($"{Photos(hotelId)}/{photo.Id}/approve", null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
            Assert.Equal(photo.Id, Assert.Single(await ListAsync(anonymous, hotelId)));
            var published = await anonymous.GetAsync(file, Ct);
            Assert.Equal(HttpStatusCode.OK, published.StatusCode);
            Assert.Equal("image/webp", published.Content.Headers.ContentType!.MediaType);
            Assert.Equal(TimeSpan.FromMinutes(5), published.Headers.CacheControl!.MaxAge);
            Assert.True(published.Headers.CacheControl.Public);
            Assert.Equal(
                HttpStatusCode.OK, (await anonymous.GetAsync($"{Photos(hotelId)}/{photo.Id}/thumbnail", Ct)).StatusCode);

            // An admin can also take an approved photo down.
            var reject = await admin.PostAsync($"{Photos(hotelId)}/{photo.Id}/reject", null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, reject.StatusCode);
            Assert.Empty(await ListAsync(anonymous, hotelId));
            Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync(file, Ct)).StatusCode);
        }

        [Fact]
        public async Task An_admins_own_upload_needs_no_review()
        {
            var hotelId = await Data.AddHotelAsync();

            var photo = await UploadOkAsync(await AdminAsync(), hotelId);

            Assert.Equal(PhotoStatus.Approved, photo.Status);
        }

        [Theory]
        [InlineData(HotelStatus.PendingReview)]
        [InlineData(HotelStatus.Suspended)]
        public async Task Photos_of_a_hotel_that_is_not_active_are_not_public(HotelStatus status)
        {
            var hotelId = await Data.AddHotelAsync();
            var photo = await UploadOkAsync(await AdminAsync(), hotelId);
            await Fixture.WithDbAsync(context => context.Hotels
                .Where(h => h.Id == hotelId)
                .ExecuteUpdateAsync(set => set.SetProperty(h => h.Status, status), Ct));
            var anonymous = Fixture.CreateAnonymousClient();

            var list = await anonymous.GetAsync(Photos(hotelId), Ct);
            var file = await anonymous.GetAsync($"{Photos(hotelId)}/{photo.Id}/large", Ct);

            Assert.Equal(HttpStatusCode.NotFound, list.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, file.StatusCode);
        }

        [Fact]
        public async Task Only_the_hotels_team_and_admins_may_change_its_photos()
        {
            var (hotelId, owner) = await HotelWithOwnerAsync();
            var (otherHotelId, stranger) = await HotelWithOwnerAsync();
            var anonymous = Fixture.CreateAnonymousClient();
            var photo = await UploadOkAsync(owner, hotelId);
            var order = new { photoIds = new[] { photo.Id } };

            Assert.Equal(HttpStatusCode.Unauthorized, (await UploadAsync(anonymous, hotelId)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await UploadAsync(stranger, hotelId)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.PutAsJsonAsync($"{Photos(hotelId)}/order", order, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"{Photos(hotelId)}/{photo.Id}", Ct)).StatusCode);
            // A photo cannot be reached through another hotel, even by that hotel's owner.
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.DeleteAsync($"{Photos(otherHotelId)}/{photo.Id}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Photos(otherHotelId)}/{photo.Id}/large", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"{Photos(hotelId)}/{photo.Id}/large", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync($"{Photos(hotelId)}/{photo.Id}/approve", null, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.PostAsync($"{Photos(hotelId)}/{photo.Id}/reject", null, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await owner.GetAsync("/api/photos", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/photos", Ct)).StatusCode);
            Assert.Equal(photo.Id, Assert.Single(await ListAsync(owner, hotelId)));
        }

        [Fact]
        public async Task A_file_that_is_not_a_usable_image_is_refused_and_nothing_is_stored()
        {
            var (hotelId, owner) = await HotelWithOwnerAsync();

            var text = await UploadAsync(owner, hotelId, "<svg onload=alert(1)>"u8.ToArray());
            var tooLarge = await UploadAsync(owner, hotelId, new byte[PhotoLimits.FileMaxBytes + 1]);

            Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, tooLarge.StatusCode);
            Assert.Empty(await ListAsync(owner, hotelId));
            Assert.Empty(Fixture.Files.Keys);
        }

        [Fact]
        public async Task Parallel_uploads_cannot_pass_the_limit_and_the_refused_ones_leave_no_files()
        {
            var (hotelId, owner) = await HotelWithOwnerAsync();
            await SeedAsync(hotelId, PhotoLimits.PerHotelMax - 1);

            var results = await RunInParallelAsync(Enumerable.Range(0, 4).Select(
                _ => (Func<Task<HttpStatusCode>>)(async () => (await UploadAsync(owner, hotelId)).StatusCode)));

            Assert.Single(results, status => status == HttpStatusCode.Created);
            Assert.Equal(3, results.Count(status => status == HttpStatusCode.Conflict));
            Assert.Equal(PhotoLimits.PerHotelMax, (await ListAsync(owner, hotelId)).Count);
            // The large file and the thumbnail of the one that got in.
            Assert.Equal(2, Fixture.Files.Keys.Count);
        }

        [Fact]
        public async Task A_storage_failure_leaves_no_photo_behind()
        {
            var (hotelId, owner) = await HotelWithOwnerAsync();
            Fixture.Files.Unavailable = true;

            var response = await UploadAsync(owner, hotelId);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Empty(await ListAsync(owner, hotelId));
        }

        [Fact]
        public async Task The_first_approved_photo_in_the_hotels_order_is_the_cover_in_search()
        {
            var room = await Data.AddRoomTypeAsync();
            var admin = await AdminAsync();
            var first = await UploadOkAsync(admin, room.HotelId);
            var second = await UploadOkAsync(admin, room.HotelId);

            Assert.Equal(first.Id, await CoverAsync());

            var reorder = await admin.PutAsJsonAsync(
                $"{Photos(room.HotelId)}/order", new { photoIds = new[] { second.Id, first.Id } }, Ct);

            Assert.Equal(HttpStatusCode.NoContent, reorder.StatusCode);
            Assert.Equal(new[] { second.Id, first.Id }, await ListAsync(admin, room.HotelId));
            Assert.Equal(second.Id, await CoverAsync());

            await admin.PostAsync($"{Photos(room.HotelId)}/{second.Id}/reject", null, Ct);

            Assert.Equal(first.Id, await CoverAsync());

            async Task<Guid?> CoverAsync()
            {
                var checkIn = Today.AddDays(5);
                var results = await Fixture.CreateAnonymousClient().GetFromJsonAsync<List<RoomTypeSearchResultDto>>(
                    $"/api/search/room-types?city=Lviv&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkIn.AddDays(1):yyyy-MM-dd}&guests=1", Ct);
                return Assert.Single(results!).CoverPhotoId;
            }
        }

        [Fact]
        public async Task A_new_order_must_name_every_photo_of_the_hotel_exactly_once()
        {
            var (hotelId, owner) = await HotelWithOwnerAsync();
            var first = await UploadOkAsync(owner, hotelId);
            var second = await UploadOkAsync(owner, hotelId);

            foreach (var ids in new[] { new[] { first.Id }, [first.Id, first.Id], [first.Id, Guid.NewGuid()] })
            {
                var response = await owner.PutAsJsonAsync($"{Photos(hotelId)}/order", new { photoIds = ids }, Ct);
                Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            }

            Assert.Equal(new[] { first.Id, second.Id }, await ListAsync(owner, hotelId));
        }

        [Fact]
        public async Task Deleting_a_photo_removes_its_files()
        {
            var (hotelId, owner) = await HotelWithOwnerAsync();
            var photo = await UploadOkAsync(owner, hotelId);

            var delete = await owner.DeleteAsync($"{Photos(hotelId)}/{photo.Id}", Ct);
            var again = await owner.DeleteAsync($"{Photos(hotelId)}/{photo.Id}", Ct);

            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
            Assert.Empty(await ListAsync(owner, hotelId));
            Assert.Empty(Fixture.Files.Keys);
        }
    }
}
