using System.Net;
using System.Net.Http.Json;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    // Check-in with room assignment, and check-out.
    public class StayTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task<HttpClient> AdminClientAsync() => Fixture.CreateClientFor(await Data.AddAdminAsync());

        private static Task<HttpResponseMessage> CheckInAsync(HttpClient client, Guid bookingId, Guid roomId) =>
            client.PostAsJsonAsync($"/api/bookings/{bookingId}/check-in", new { roomId }, Ct);

        private static Task<HttpResponseMessage> CheckOutAsync(HttpClient client, Guid bookingId) =>
            client.PostAsync($"/api/bookings/{bookingId}/check-out", null, Ct);

        private async Task<Booking> ConfirmedStayAsync(RoomTypeSeed room, int fromDay = 0, int toDay = 3) =>
            await Data.AddBookingAsync(
                await Data.AddUserAsync(), room.Id, Today.AddDays(fromDay), Today.AddDays(toDay), Status.Confirmed);

        [Fact]
        public async Task CheckIn_ConfirmedBooking_AssignsTheRoom()
        {
            var admin = await AdminClientAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await ConfirmedStayAsync(room);

            var response = await CheckInAsync(admin, booking.Id, room.RoomIds[0]);
            var read = await ReadBookingAsync(await admin.GetAsync($"/api/bookings/{booking.Id}", Ct));

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(Status.CheckedIn, read.Status);
            Assert.Equal(room.RoomIds[0], read.RoomId);
        }

        [Fact]
        public async Task CheckIn_WrongRoomOrTooEarly_IsRejected()
        {
            var admin = await AdminClientAsync();
            var room = await Data.AddRoomTypeAsync();
            var other = await Data.AddRoomTypeAsync(hotelId: room.HotelId);
            var booking = await ConfirmedStayAsync(room);
            var later = await ConfirmedStayAsync(other, fromDay: 2);

            var otherType = await CheckInAsync(admin, booking.Id, other.RoomIds[0]);
            var unknownRoom = await CheckInAsync(admin, booking.Id, Guid.NewGuid());
            var unknownBooking = await CheckInAsync(admin, Guid.NewGuid(), room.RoomIds[0]);
            var tooEarly = await CheckInAsync(admin, later.Id, other.RoomIds[0]);

            Assert.Equal(HttpStatusCode.BadRequest, otherType.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, unknownRoom.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, unknownBooking.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, tooEarly.StatusCode);
        }

        [Fact]
        public async Task CheckIn_TwoGuestsIntoOneRoomAtOnce_ExactlyOneGetsIt()
        {
            var admin = await AdminClientAsync();

            for (var round = 0; round < 5; round++)
            {
                var room = await Data.AddRoomTypeAsync(rooms: 2);
                var first = await ConfirmedStayAsync(room);
                var second = await ConfirmedStayAsync(room);

                var responses = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await CheckInAsync(admin, first.Id, room.RoomIds[0])).StatusCode,
                    async () => (await CheckInAsync(admin, second.Id, room.RoomIds[0])).StatusCode
                ]);

                Assert.Equal(
                    [HttpStatusCode.NoContent, HttpStatusCode.Conflict],
                    responses.OrderBy(code => code));
                Assert.Equal(1, await Fixture.WithDbAsync(context =>
                    context.Bookings.CountAsync(b => b.RoomId == room.RoomIds[0] && b.Status == Status.CheckedIn, Ct)));
            }
        }

        [Fact]
        public async Task CheckOut_Early_FreesTheRemainingNights()
        {
            var admin = await AdminClientAsync();
            var guest = Fixture.CreateClientFor(await Data.AddUserAsync());
            var room = await Data.AddRoomTypeAsync();
            var booking = await ConfirmedStayAsync(room, fromDay: 0, toDay: 4);
            await CheckInAsync(admin, booking.Id, room.RoomIds[0]);
            var start = Today;
            Fixture.Time.Advance(TimeSpan.FromDays(2));
            // The access token of the fixture clock has expired after two days.
            admin = await AdminClientAsync();
            guest = Fixture.CreateClientFor(await Data.AddUserAsync());

            var response = await CheckOutAsync(admin, booking.Id);
            var rebooked = await PostBookingAsync(guest, room.Id, Today, start.AddDays(4));

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(Status.CheckedOut, (await LoadBookingAsync(booking.Id)).Status);
            Assert.Equal(HttpStatusCode.Created, rebooked.StatusCode);
            var booked = await Fixture.WithDbAsync(context => context.InventoryDays
                .Where(d => d.RoomTypeId == room.Id).OrderBy(d => d.Date).Select(d => d.Booked).ToListAsync(Ct));
            Assert.Equal([1, 1, 0, 0], booked);
        }

        [Fact]
        public async Task CheckOut_NotCheckedIn_ReturnsConflict()
        {
            var admin = await AdminClientAsync();
            var booking = await ConfirmedStayAsync(await Data.AddRoomTypeAsync());

            var response = await CheckOutAsync(admin, booking.Id);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Fact]
        public async Task CheckInAndCheckOut_AreForAdminsOnly()
        {
            var owner = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(owner, room.Id, Today, Today.AddDays(1), Status.Confirmed);
            var anonymous = Fixture.CreateAnonymousClient();
            var guest = Fixture.CreateClientFor(owner);

            Assert.Equal(HttpStatusCode.Unauthorized, (await CheckInAsync(anonymous, booking.Id, room.RoomIds[0])).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await CheckInAsync(guest, booking.Id, room.RoomIds[0])).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await CheckOutAsync(anonymous, booking.Id)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await CheckOutAsync(guest, booking.Id)).StatusCode);
        }
    }
}
