using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Hotels;
using booking.DTOs.Search;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    // "Today" is the date at the hotel. The test clock starts at 2030-01-15 12:00 UTC, when it is already the 16th
    // on Kiritimati (UTC+14) and still the 15th in Pago Pago (UTC-11).
    public class HotelTimeZoneTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private const string Kiritimati = "Pacific/Kiritimati";
        private const string PagoPago = "Pacific/Pago_Pago";

        private async Task<RoomTypeSeed> RoomInZoneAsync(string zone)
        {
            var room = await Data.AddRoomTypeAsync();
            await Fixture.WithDbAsync(async c =>
            {
                var hotel = await c.Hotels.SingleAsync(h => h.Id == room.HotelId, Ct);
                hotel.TimeZoneId = zone;
                await c.SaveChangesAsync(Ct);
            });
            return room;
        }

        private async Task<HttpStatusCode> BookAsync(RoomTypeSeed room, DateOnly checkIn)
        {
            var guest = Fixture.CreateClientFor(await Data.AddUserAsync());
            return (await guest.PostAsJsonAsync(
                "/api/bookings", new { roomTypeId = room.Id, checkIn, checkOut = checkIn.AddDays(1) }, Ct)).StatusCode;
        }

        [Fact]
        public async Task ABookingCannotStartBeforeTodayAtTheHotel()
        {
            var east = await RoomInZoneAsync(Kiritimati);
            var utc = await RoomInZoneAsync("UTC");
            var utcToday = Today;

            var atEast = await BookAsync(east, utcToday);
            var atEastTomorrow = await BookAsync(east, utcToday.AddDays(1));
            var atUtc = await BookAsync(utc, utcToday);

            Assert.Equal(HttpStatusCode.BadRequest, atEast);
            Assert.Equal(HttpStatusCode.Created, atEastTomorrow);
            Assert.Equal(HttpStatusCode.Created, atUtc);
        }

        [Fact]
        public async Task ADateThatIsYesterdayInUtcCanStillBeBookedWhereItIsStillToday()
        {
            var west = await RoomInZoneAsync(PagoPago);
            var utc = await RoomInZoneAsync("UTC");
            // 05:00 UTC on the 16th: the 15th in Pago Pago.
            Fixture.Time.Advance(TimeSpan.FromHours(17));
            var fifteenth = new DateOnly(2030, 1, 15);

            var atWest = await BookAsync(west, fifteenth);
            var atUtc = await BookAsync(utc, fifteenth);

            Assert.Equal(HttpStatusCode.Created, atWest);
            Assert.Equal(HttpStatusCode.BadRequest, atUtc);
        }

        [Fact]
        public async Task SearchLeavesOutHotelsWhereTheDateIsAlreadyPast_AndKeepsTheOthers()
        {
            var east = await RoomInZoneAsync(Kiritimati);
            var utc = await RoomInZoneAsync("UTC");
            var checkIn = Today;

            var results = await Fixture.CreateAnonymousClient().GetFromJsonAsync<List<RoomTypeSearchResultDto>>(
                $"/api/search/room-types?city=Lviv&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkIn.AddDays(1):yyyy-MM-dd}&guests=1", Ct);

            Assert.DoesNotContain(results!, r => r.RoomTypeId == east.Id);
            Assert.Contains(results!, r => r.RoomTypeId == utc.Id);
        }

        [Fact]
        public async Task PricesOfAPastNightAtTheHotelCannotBeChanged()
        {
            var owner = await Data.AddUserAsync();
            var east = await RoomInZoneAsync(Kiritimati);
            await Data.AddMemberAsync(east.HotelId, owner);
            var client = Fixture.CreateClientFor(owner);

            var past = await client.PutAsJsonAsync(
                $"/api/roomtypes/{east.Id}/prices", new { from = Today, to = Today.AddDays(1), price = 90m }, Ct);
            var future = await client.PutAsJsonAsync(
                $"/api/roomtypes/{east.Id}/prices", new { from = Today.AddDays(1), to = Today.AddDays(2), price = 90m }, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, future.StatusCode);
        }

        [Fact]
        public async Task AHotelStartsInUtc_TakesAKnownZone_AndRefusesAnUnknownOne()
        {
            var client = Fixture.CreateClientFor(await Data.AddUserAsync());
            object Body(string? zone) => new { name = "Zoned", address = "Main street 1", city = "Lviv", timeZoneId = zone };

            var plain = await client.PostAsJsonAsync("/api/hotels", Body(null), Ct);
            var kyiv = await client.PostAsJsonAsync("/api/hotels", Body("Europe/Kyiv"), Ct);
            var bad = await client.PostAsJsonAsync("/api/hotels", Body("Mars/Olympus"), Ct);

            Assert.Equal("UTC", (await plain.Content.ReadFromJsonAsync<HotelDto>(Ct))!.TimeZoneId);
            Assert.Equal("Europe/Kyiv", (await kyiv.Content.ReadFromJsonAsync<HotelDto>(Ct))!.TimeZoneId);
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }

        [Fact]
        public async Task ChangingTheZoneKeepsAnApprovedHotelPublic_AndLeavingItOutKeepsTheOldOne()
        {
            var owner = await Data.AddUserAsync();
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, owner);
            var client = Fixture.CreateClientFor(owner);
            object Body(string? zone) => new { name = "Test Hotel", address = "Main street 1", city = "Lviv", timeZoneId = zone };

            var change = await client.PutAsJsonAsync($"/api/hotels/{hotel}", Body("Europe/Kyiv"), Ct);
            var omit = await client.PutAsJsonAsync($"/api/hotels/{hotel}", Body(null), Ct);
            var stored = await Fixture.WithDbAsync(c => c.Hotels.SingleAsync(h => h.Id == hotel, Ct));

            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, omit.StatusCode);
            Assert.Equal(("Europe/Kyiv", HotelStatus.Active), (stored.TimeZoneId, stored.Status));
        }
    }
}
