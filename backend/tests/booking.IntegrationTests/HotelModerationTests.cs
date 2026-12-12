using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Hotels;
using booking.DTOs.Search;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    // A hotel that is not active is invisible to the public and cannot be booked.
    public class HotelModerationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private Task SetStatusAsync(Guid hotelId, HotelStatus status) =>
            Fixture.WithDbAsync(context => context.Hotels
                .Where(h => h.Id == hotelId)
                .ExecuteUpdateAsync(set => set.SetProperty(h => h.Status, status), Ct));

        [Theory]
        [InlineData(HotelStatus.PendingReview)]
        [InlineData(HotelStatus.Suspended)]
        public async Task NotActiveHotel_IsHiddenFromThePublicAndCannotBeBooked(HotelStatus status)
        {
            var room = await Data.AddRoomTypeAsync();
            await SetStatusAsync(room.HotelId, status);
            var anonymous = Fixture.CreateAnonymousClient();
            var guest = Fixture.CreateClientFor(await Data.AddUserAsync());
            var checkIn = Today.AddDays(5);

            var hotels = await anonymous.GetFromJsonAsync<List<HotelDto>>("/api/hotels", Ct);
            var hotel = await anonymous.GetAsync($"/api/hotels/{room.HotelId}", Ct);
            var types = await anonymous.GetFromJsonAsync<List<object>>("/api/roomtypes", Ct);
            var type = await anonymous.GetAsync($"/api/roomtypes/{room.Id}", Ct);
            var search = await anonymous.GetFromJsonAsync<List<RoomTypeSearchResultDto>>(
                $"/api/search/room-types?city=Lviv&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkIn.AddDays(1):yyyy-MM-dd}&guests=1", Ct);
            var booking = await PostBookingAsync(guest, room.Id, checkIn, checkIn.AddDays(1));

            Assert.Empty(hotels!);
            Assert.Equal(HttpStatusCode.NotFound, hotel.StatusCode);
            Assert.Empty(types!);
            Assert.Equal(HttpStatusCode.NotFound, type.StatusCode);
            Assert.Empty(search!);
            Assert.Equal(HttpStatusCode.NotFound, booking.StatusCode);
        }

        [Fact]
        public async Task Admin_SeesPendingHotelsAndApprovesThem()
        {
            var room = await Data.AddRoomTypeAsync();
            await SetStatusAsync(room.HotelId, HotelStatus.PendingReview);
            var admin = Fixture.CreateClientFor(await Data.AddAdminAsync());

            var pending = await admin.GetFromJsonAsync<List<HotelDto>>("/api/hotels?status=PendingReview", Ct);
            var approve = await admin.PostAsync($"/api/hotels/{room.HotelId}/approve", null, Ct);
            var again = await admin.PostAsync($"/api/hotels/{room.HotelId}/approve", null, Ct);
            var visible = await Fixture.CreateAnonymousClient().GetAsync($"/api/hotels/{room.HotelId}", Ct);

            Assert.Equal(room.HotelId, Assert.Single(pending!).Id);
            Assert.Equal(HttpStatusCode.NoContent, approve.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
            Assert.Equal(HttpStatusCode.OK, visible.StatusCode);
        }

        [Theory]
        [InlineData("approve")]
        [InlineData("suspend")]
        public async Task Moderation_IsForAdminsOnly(string action)
        {
            var hotel = await Data.AddHotelAsync();
            var path = $"/api/hotels/{hotel}/{action}";

            var anonymous = await Fixture.CreateAnonymousClient().PostAsync(path, null, Ct);
            var user = await Fixture.CreateClientFor(await Data.AddUserAsync()).PostAsync(path, null, Ct);

            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, user.StatusCode);
        }
    }
}
