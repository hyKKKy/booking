using System.Net;
using System.Net.Http.Json;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    // Parallel requests against the real database. Each scenario repeats a few rounds,
    // because a race that goes right once proves little.
    public class BookingConcurrencyTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private const int Rounds = 5;

        [Fact]
        public async Task CreateBooking_LastRoomRequestedInParallel_ExactlyOneSucceeds()
        {
            var guests = await AddGuestClientsAsync(10);

            for (var round = 0; round < Rounds; round++)
            {
                var room = await Data.AddRoomTypeAsync(rooms: 1);
                var checkIn = Today.AddDays(10);

                var responses = await RunInParallelAsync(
                    guests.Select<HttpClient, Func<Task<HttpResponseMessage>>>(
                        client => () => PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(2))));

                Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
                Assert.All(
                    responses.Where(r => r.StatusCode != HttpStatusCode.Created),
                    r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
                Assert.Equal(1, await CountActiveBookingsAsync(room.Id));
            }
        }

        [Fact]
        public async Task CreateBooking_OverlappingStaysForLastRoom_ExactlyOneSucceeds()
        {
            // Different dates that all contain the night start+5: availability is decided per night, not per request.
            var guests = await AddGuestClientsAsync(6);

            for (var round = 0; round < Rounds; round++)
            {
                var room = await Data.AddRoomTypeAsync(rooms: 1);
                var start = Today.AddDays(10);

                var responses = await RunInParallelAsync(guests.Select<HttpClient, Func<Task<HttpResponseMessage>>>(
                    (client, index) => () => PostBookingAsync(client, room.Id, start.AddDays(index), start.AddDays(index + 6))));

                Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
                Assert.Equal(1, await CountActiveBookingsAsync(room.Id));
            }
        }

        [Fact]
        public async Task CreateBooking_MoreRequestsThanRooms_NeverSellsMoreThanTheRooms()
        {
            // Not "exactly N": a request that keeps losing the race gives up after its retries with 409.
            // What must never happen is an oversold room or a response that disagrees with the database.
            const int rooms = 3;
            var guests = await AddGuestClientsAsync(12);

            for (var round = 0; round < Rounds; round++)
            {
                var room = await Data.AddRoomTypeAsync(rooms: rooms);
                var checkIn = Today.AddDays(10);

                var responses = await RunInParallelAsync(
                    guests.Select<HttpClient, Func<Task<HttpResponseMessage>>>(
                        client => () => PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(2))));

                var created = responses.Count(r => r.StatusCode == HttpStatusCode.Created);
                Assert.InRange(created, 1, rooms);
                Assert.All(
                    responses.Where(r => r.StatusCode != HttpStatusCode.Created),
                    r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
                Assert.Equal(created, await CountActiveBookingsAsync(room.Id));
            }
        }

        [Fact]
        public async Task CreateBooking_SameUserRepeatsRequestForLastRoom_ExactlyOneSucceeds()
        {
            // Not idempotency: with several free rooms the same user would get several bookings,
            // because requests carry no Idempotency-Key yet.
            var guest = await Data.AddUserAsync();
            var client = Fixture.CreateClientFor(guest);
            var room = await Data.AddRoomTypeAsync(rooms: 1);
            var checkIn = Today.AddDays(4);

            var responses = await RunInParallelAsync(
                Enumerable.Range(0, 4).Select<int, Func<Task<HttpResponseMessage>>>(
                    _ => () => PostBookingAsync(client, room.Id, checkIn, checkIn.AddDays(1))));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            Assert.Equal(1, await CountActiveBookingsAsync(room.Id));
        }

        [Fact]
        public async Task ConfirmAndCancel_Racing_ExactlyOneFinalStateAndResponsesAgreeWithIt()
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var guestClient = Fixture.CreateClientFor(guest);
            var adminClient = Fixture.CreateClientFor(admin);

            for (var round = 0; round < Rounds * 2; round++)
            {
                var room = await Data.AddRoomTypeAsync();
                var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(6));

                var results = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await adminClient.PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct)).StatusCode,
                    async () => (await guestClient.PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct)).StatusCode
                ]);
                var (confirm, cancel) = (results[0], results[1]);
                var final = (await LoadBookingAsync(booking.Id)).Status;

                // Cancelling always works from Pending and from Confirmed, so it cannot fail unless it lost
                // the race on the row version; confirming fails once the booking is cancelled.
                Assert.NotEqual((HttpStatusCode.Conflict, HttpStatusCode.Conflict), (confirm, cancel));
                Assert.Equal(cancel == HttpStatusCode.NoContent ? Status.Cancelled : Status.Confirmed, final);
                if (final == Status.Confirmed)
                {
                    Assert.Equal(HttpStatusCode.NoContent, confirm);
                }
            }
        }

        [Fact]
        public async Task MoveRoomAndCreateBooking_Racing_NeverLeaveMoreBookingsThanRooms()
        {
            var admin = await Data.AddAdminAsync();
            var guest = await Data.AddUserAsync();
            var adminClient = Fixture.CreateClientFor(admin);
            var guestClient = Fixture.CreateClientFor(guest);

            for (var round = 0; round < Rounds * 2; round++)
            {
                var source = await Data.AddRoomTypeAsync(rooms: 1);
                var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
                var checkIn = Today.AddDays(5);

                var results = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await adminClient.PutAsJsonAsync(
                        $"/api/rooms/{source.RoomIds[0]}", new { number = "X1", roomTypeId = target.Id }, Ct)).StatusCode,
                    async () => (await PostBookingAsync(guestClient, source.Id, checkIn, checkIn.AddDays(2))).StatusCode
                ]);

                // Both cannot win: whichever commits second fails the version check and sees the new state.
                var (move, booking) = (results[0], results[1]);
                Assert.True(
                    (move, booking) is (HttpStatusCode.NoContent, HttpStatusCode.Conflict)
                        or (HttpStatusCode.Conflict, HttpStatusCode.Created),
                    $"Unexpected outcome: move {move}, booking {booking}.");

                var roomsLeft = await Fixture.WithDbAsync(context =>
                    context.Rooms.CountAsync(r => r.RoomTypeId == source.Id, Ct));
                Assert.True(
                    await CountActiveBookingsAsync(source.Id) <= roomsLeft,
                    "A booking was accepted for a room type that lost its only room.");
            }
        }

        [Fact]
        public async Task EditRoomTypeAndCreateBooking_Racing_BookingAlwaysSucceedsAndEditNeverFails()
        {
            var admin = await Data.AddAdminAsync();
            var guest = await Data.AddUserAsync();
            var adminClient = Fixture.CreateClientFor(admin);
            var guestClient = Fixture.CreateClientFor(guest);

            for (var round = 0; round < Rounds * 2; round++)
            {
                var room = await Data.AddRoomTypeAsync();
                var checkIn = Today.AddDays(5);

                var results = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await adminClient.PutAsJsonAsync(
                        $"/api/roomtypes/{room.Id}", new { name = $"Edited {round}", capacity = 3, basePrice = 90 }, Ct)).StatusCode,
                    async () => (await PostBookingAsync(guestClient, room.Id, checkIn, checkIn.AddDays(1))).StatusCode
                ]);

                // The edit may lose to the booking (409); the booking retries and always succeeds.
                Assert.Contains(results[0], new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict });
                Assert.Equal(HttpStatusCode.Created, results[1]);
            }
        }

        [Fact]
        public async Task CreateRoomType_SameNameInParallel_ExactlyOneSucceeds()
        {
            // The name check and the insert are not atomic; the unique index (SQLSTATE 23505) decides.
            var admin = await Data.AddAdminAsync();
            var client = Fixture.CreateClientFor(admin);
            var hotel = await Data.AddHotelAsync();

            var responses = await RunInParallelAsync(
                Enumerable.Range(0, 8).Select<int, Func<Task<HttpResponseMessage>>>(_ => () => client.PostAsJsonAsync(
                    "/api/roomtypes", new { name = "Suite", capacity = 2, basePrice = 100, hotelId = hotel }, Ct)));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            Assert.All(
                responses.Where(r => r.StatusCode != HttpStatusCode.Created),
                r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        }

        private async Task<List<HttpClient>> AddGuestClientsAsync(int count)
        {
            var clients = new List<HttpClient>();
            for (var i = 0; i < count; i++)
            {
                clients.Add(Fixture.CreateClientFor(await Data.AddUserAsync()));
            }

            return clients;
        }
    }
}
