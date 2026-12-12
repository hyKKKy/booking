using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Bookings;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    public class BookingFlowTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        [Fact]
        public async Task CreateBooking_ValidStay_ReturnsPendingBookingWithServerSidePrice()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(basePrice: 100m);
            var checkIn = Today.AddDays(10);
            await Data.AddPriceOverrideAsync(room.Id, checkIn.AddDays(1), 250m);

            var response = await PostBookingAsync(Fixture.CreateClientFor(guest), room.Id, checkIn, checkIn.AddDays(3));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var created = await ReadBookingAsync(response);
            Assert.Equal(Status.Pending, created.Status);
            Assert.Equal(450m, created.TotalPrice); // 100 + 250 + 100
            Assert.Equal(Fixture.Time.GetUtcNow(), created.CreatedAt);
            Assert.EndsWith($"/api/Bookings/{created.Id}", response.Headers.Location!.AbsolutePath, StringComparison.OrdinalIgnoreCase);

            var stored = await LoadBookingAsync(created.Id);
            Assert.Equal(guest.Id, stored.UserId);
        }

        [Fact]
        public async Task CreateBooking_ClientSendsServerOwnedFields_TheyAreIgnored()
        {
            var guest = await Data.AddUserAsync();
            var someoneElse = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(basePrice: 100m);
            var checkIn = Today.AddDays(5);

            var response = await Fixture.CreateClientFor(guest).PostAsJsonAsync("/api/bookings", new
            {
                roomTypeId = room.Id,
                checkIn,
                checkOut = checkIn.AddDays(2),
                userId = someoneElse.Id,
                totalPrice = 1m,
                status = "Confirmed"
            }, Ct);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var stored = await LoadBookingAsync((await ReadBookingAsync(response)).Id);
            Assert.Equal(guest.Id, stored.UserId);
            Assert.Equal(200m, stored.TotalPrice);
            Assert.Equal(Status.Pending, stored.Status);
        }

        [Fact]
        public async Task CreateBooking_PriceChangesAfterwards_StoredTotalStaysTheSame()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(basePrice: 100m);
            var checkIn = Today.AddDays(5);
            var client = Fixture.CreateClientFor(guest);
            var created = await ReadBookingAsync(await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(2)));

            await Data.AddPriceOverrideAsync(room.Id, checkIn, 999m);

            var stored = await LoadBookingAsync(created.Id);
            Assert.Equal(200m, stored.TotalPrice);
        }

        [Fact]
        public async Task CreateBooking_ExpectedTotalIsStillRight_Books()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(basePrice: 100m);
            var checkIn = Today.AddDays(5);

            var response = await Fixture.CreateClientFor(guest).PostAsJsonAsync(
                "/api/bookings",
                new { roomTypeId = room.Id, checkIn, checkOut = checkIn.AddDays(2), expectedTotal = 200m }, Ct);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_PriceChangedSinceTheQuote_ReturnsNewTotalAndKeepsTheRoomFree()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(basePrice: 100m);
            var checkIn = Today.AddDays(5);
            await Data.AddPriceOverrideAsync(room.Id, checkIn, 150m);
            var client = Fixture.CreateClientFor(guest);

            var response = await client.PostAsJsonAsync(
                "/api/bookings",
                new { roomTypeId = room.Id, checkIn, checkOut = checkIn.AddDays(2), expectedTotal = 200m }, Ct);
            var problem = await response.Content.ReadAsStringAsync(Ct);
            var retry = await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(2));

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            using var json = System.Text.Json.JsonDocument.Parse(problem);
            Assert.Equal("booking.price_changed", json.RootElement.GetProperty("code").GetString());
            Assert.Equal(250m, json.RootElement.GetProperty("currentTotal").GetDecimal());
            Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        }

        [Theory]
        [InlineData(-1, 2)] // starts yesterday
        [InlineData(2, 2)] // no nights
        [InlineData(3, 1)] // check-out before check-in
        [InlineData(1, 32)] // 31 nights
        public async Task CreateBooking_InvalidStay_ReturnsBadRequest(int checkInOffset, int checkOutOffset)
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();

            var response = await PostBookingAsync(
                Fixture.CreateClientFor(guest), room.Id, Today.AddDays(checkInOffset), Today.AddDays(checkOutOffset));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_ThirtyNights_IsAllowed()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();

            var response = await PostBookingAsync(Fixture.CreateClientFor(guest), room.Id, Today, Today.AddDays(30));

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_DayPasses_TheSameCheckInIsNoLongerAllowed()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 2);
            var client = Fixture.CreateClientFor(guest);
            var checkIn = Today;

            var before = await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(1));
            Fixture.Time.Advance(TimeSpan.FromDays(1));
            var after = await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(1));

            Assert.Equal(HttpStatusCode.Created, before.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, after.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_MissingDate_ReturnsBadRequest()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();

            var response = await Fixture.CreateClientFor(guest).PostAsJsonAsync(
                "/api/bookings", new { roomTypeId = room.Id, checkIn = Today.AddDays(1) }, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_UnknownRoomType_ReturnsNotFound()
        {
            var guest = await Data.AddUserAsync();

            var response = await PostBookingAsync(
                Fixture.CreateClientFor(guest), Guid.NewGuid(), Today.AddDays(1), Today.AddDays(2));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_AllRoomsTaken_ReturnsConflict()
        {
            var first = await Data.AddUserAsync();
            var second = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var checkIn = Today.AddDays(3);
            await PostBookingAsync(Fixture.CreateClientFor(first), room.Id, checkIn, checkIn.AddDays(3));

            var overlapping = await PostBookingAsync(
                Fixture.CreateClientFor(second), room.Id, checkIn.AddDays(2), checkIn.AddDays(5));

            Assert.Equal(HttpStatusCode.Conflict, overlapping.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_StaysTouchOnCheckOutDay_BothAreAccepted()
        {
            var first = await Data.AddUserAsync();
            var second = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var middle = Today.AddDays(10);

            var before = await PostBookingAsync(Fixture.CreateClientFor(first), room.Id, middle.AddDays(-2), middle);
            var after = await PostBookingAsync(Fixture.CreateClientFor(second), room.Id, middle, middle.AddDays(2));

            Assert.Equal(HttpStatusCode.Created, before.StatusCode);
            Assert.Equal(HttpStatusCode.Created, after.StatusCode);
        }

        [Fact]
        public async Task CreateBooking_AfterCancellation_RoomIsAvailableAgain()
        {
            var first = await Data.AddUserAsync();
            var second = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var checkIn = Today.AddDays(3);
            var firstClient = Fixture.CreateClientFor(first);
            var created = await ReadBookingAsync(await PostBookingAsync(firstClient, room.Id, checkIn, checkIn.AddDays(2)));

            var cancel = await firstClient.PostAsync($"/api/bookings/{created.Id}/cancel", null, Ct);
            var rebook = await PostBookingAsync(Fixture.CreateClientFor(second), room.Id, checkIn, checkIn.AddDays(2));

            Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
            Assert.Equal(HttpStatusCode.Created, rebook.StatusCode);
        }

        [Fact]
        public async Task GetMyBookings_ReturnsOnlyOwnBookingsNewestFirst()
        {
            var guest = await Data.AddUserAsync();
            var other = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 3);
            var client = Fixture.CreateClientFor(guest);
            var checkIn = Today.AddDays(5);

            var older = await ReadBookingAsync(await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(1)));
            Fixture.Time.Advance(TimeSpan.FromMinutes(5));
            var newer = await ReadBookingAsync(await PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(1)));
            await PostBookingAsync(Fixture.CreateClientFor(other), room.Id, checkIn, checkIn.AddDays(1));

            var mine = await client.GetFromJsonAsync<List<BookingDto>>("/api/bookings/my", Ct);

            Assert.Equal([newer.Id, older.Id], mine!.Select(b => b.Id));
        }

        [Fact]
        public async Task CancelBooking_Twice_SecondCallReturnsConflict()
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var client = Fixture.CreateClientFor(guest);
            var created = await ReadBookingAsync(await PostBookingAsync(client, room.Id, Today.AddDays(2), Today.AddDays(3)));

            var first = await client.PostAsync($"/api/bookings/{created.Id}/cancel", null, Ct);
            var second = await client.PostAsync($"/api/bookings/{created.Id}/cancel", null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
            Assert.Equal(Status.Cancelled, (await LoadBookingAsync(created.Id)).Status);
        }

        [Fact]
        public async Task ConfirmBooking_PendingBooking_BecomesConfirmedAndCanBeCancelled()
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(2), Today.AddDays(3));
            var adminClient = Fixture.CreateClientFor(admin);

            var confirm = await adminClient.PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct);
            var confirmAgain = await adminClient.PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct);
            var cancel = await Fixture.CreateClientFor(guest).PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, confirm.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, confirmAgain.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
            Assert.Equal(Status.Cancelled, (await LoadBookingAsync(booking.Id)).Status);
        }

        [Theory]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        public async Task ConfirmBooking_NotPending_ReturnsConflict(Status status)
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(2), Today.AddDays(3), status);

            var response = await Fixture.CreateClientFor(admin).PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(status, (await LoadBookingAsync(booking.Id)).Status);
        }

        [Theory]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.CheckedOut)]
        public async Task CancelBooking_StayAlreadyStartedOrFinished_ReturnsConflict(Status status)
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(-2), Today.AddDays(1), status);

            var response = await Fixture.CreateClientFor(guest).PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }
    }
}
