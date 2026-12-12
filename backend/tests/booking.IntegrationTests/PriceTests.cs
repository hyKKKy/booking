using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Prices;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    public class PriceTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private static string Range(Guid roomType, DateOnly from, DateOnly to) =>
            $"/api/roomtypes/{roomType}/prices?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";

        private async Task<(RoomTypeSeed Room, HttpClient Client)> OwnedRoomTypeAsync()
        {
            var owner = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(basePrice: 100m);
            await Data.AddMemberAsync(room.HotelId, owner);
            return (room, Fixture.CreateClientFor(owner));
        }

        private static Task<HttpResponseMessage> SetAsync(
            HttpClient client, Guid roomType, DateOnly from, DateOnly to, decimal price) =>
            client.PutAsJsonAsync($"/api/roomtypes/{roomType}/prices", new { from, to, price }, Ct);

        [Fact]
        public async Task SetAndRemove_ChangeTheNightsOfTheRangeOnly_AndNewBookingsUseThem()
        {
            var (room, client) = await OwnedRoomTypeAsync();
            var start = Today.AddDays(10);
            var guest = Fixture.CreateClientFor(await Data.AddUserAsync());
            var before = await ReadBookingAsync(await PostBookingAsync(
                Fixture.CreateClientFor(await Data.AddUserAsync()), (await Data.AddRoomTypeAsync()).Id, start, start.AddDays(1)));

            var set = await SetAsync(client, room.Id, start, start.AddDays(3), 150m);
            var overwrite = await SetAsync(client, room.Id, start.AddDays(1), start.AddDays(2), 200.50m);
            var removed = await client.DeleteAsync(Range(room.Id, start.AddDays(2), start.AddDays(3)), Ct);
            var prices = await client.GetFromJsonAsync<List<NightlyPriceDto>>(Range(room.Id, start, start.AddDays(5)), Ct);
            var booked = await ReadBookingAsync(await PostBookingAsync(guest, room.Id, start, start.AddDays(3)));

            Assert.Equal(HttpStatusCode.NoContent, set.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, overwrite.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
            Assert.Equal([(start, 150m), (start.AddDays(1), 200.50m)], prices!.Select(p => (p.Date, p.Price)));
            Assert.Equal(450.50m, booked.TotalPrice); // 150 + 200.50 + base 100
            Assert.Equal(100m, before.TotalPrice);
        }

        [Theory]
        [InlineData(-1, 2, 100)] // starts in the past
        [InlineData(2, 2, 100)] // empty range
        [InlineData(1, 368, 100)] // 367 days
        [InlineData(700, 731, 100)] // more than two years ahead
        [InlineData(1, 2, 0)]
        [InlineData(1, 2, 100.001)]
        public async Task Set_InvalidRequest_ReturnsBadRequest(int from, int to, double price)
        {
            var (room, client) = await OwnedRoomTypeAsync();

            var response = await SetAsync(client, room.Id, Today.AddDays(from), Today.AddDays(to), (decimal)price);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Prices_OfAnotherHotel_DoNotExistForTheCaller()
        {
            var (_, client) = await OwnedRoomTypeAsync();
            var foreign = await Data.AddRoomTypeAsync();
            var (from, to) = (Today.AddDays(1), Today.AddDays(2));

            var read = await client.GetAsync(Range(foreign.Id, from, to), Ct);
            var set = await SetAsync(client, foreign.Id, from, to, 1m);
            var remove = await client.DeleteAsync(Range(foreign.Id, from, to), Ct);
            var anonymous = await Fixture.CreateAnonymousClient().GetAsync(Range(foreign.Id, from, to), Ct);

            Assert.Equal(HttpStatusCode.NotFound, read.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, set.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, remove.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }
    }
}
