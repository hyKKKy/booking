using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Bookings;
using booking.DTOs.Hotels;
using booking.DTOs.Rooms;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    // A partner creates and manages their own hotel and nothing else.
    public class PartnerAccessTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private static object HotelBody(string name) => new { name, address = "Main street 5", city = "Lviv" };

        [Fact]
        public async Task CreateHotel_ByPartner_IsPendingAndTheirs()
        {
            var partner = Fixture.CreateClientFor(await Data.AddUserAsync());

            var response = await partner.PostAsJsonAsync("/api/hotels", HotelBody("Mine"), Ct);
            var created = (await response.Content.ReadFromJsonAsync<HotelDto>(Ct))!;
            var mine = await partner.GetFromJsonAsync<List<HotelDto>>("/api/hotels/my", Ct);
            var byOwner = await partner.GetAsync($"/api/hotels/{created.Id}", Ct);
            var byPublic = await Fixture.CreateAnonymousClient().GetAsync($"/api/hotels/{created.Id}", Ct);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.Equal(HotelStatus.PendingReview, created.Status);
            Assert.Equal(created.Id, Assert.Single(mine!).Id);
            Assert.Equal(HttpStatusCode.OK, byOwner.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, byPublic.StatusCode);
        }

        [Fact]
        public async Task Partner_SeesAndChangesOnlyTheirOwnRooms()
        {
            var user = await Data.AddUserAsync();
            var own = await Data.AddRoomTypeAsync(rooms: 1);
            var foreign = await Data.AddRoomTypeAsync(rooms: 1);
            await Data.AddMemberAsync(own.HotelId, user);
            var client = Fixture.CreateClientFor(user);

            var rooms = await client.GetFromJsonAsync<List<RoomDto>>("/api/rooms", Ct);
            var readForeign = await client.GetAsync($"/api/rooms/{foreign.RoomIds[0]}", Ct);
            var moveForeign = await client.PutAsJsonAsync(
                $"/api/rooms/{foreign.RoomIds[0]}", new { number = "Z", roomTypeId = own.Id }, Ct);
            var moveToForeign = await client.PutAsJsonAsync(
                $"/api/rooms/{own.RoomIds[0]}", new { number = "Z", roomTypeId = foreign.Id }, Ct);

            Assert.Equal(own.RoomIds[0], Assert.Single(rooms!).Id);
            Assert.Equal(HttpStatusCode.NotFound, readForeign.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, moveForeign.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, moveToForeign.StatusCode);
        }

        [Theory]
        [InlineData(MemberRole.Owner)]
        [InlineData(MemberRole.Manager)]
        public async Task Member_RunsAStayOfTheirHotel(MemberRole role)
        {
            var member = await Data.AddUserAsync();
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(room.HotelId, member, role);
            var booking = await Data.AddBookingAsync(guest, room.Id, Today, Today.AddDays(2));
            var client = Fixture.CreateClientFor(member);
            var path = $"/api/bookings/{booking.Id}";

            var list = await client.GetFromJsonAsync<List<HotelBookingDto>>($"/api/hotels/{room.HotelId}/bookings", Ct);
            var read = await client.GetAsync(path, Ct);
            // Payment (or an admin) confirms; the hotel cannot declare a booking paid.
            var byMember = await client.PostAsync($"{path}/confirm", null, Ct);
            var confirm = await Fixture.CreateClientFor(await Data.AddAdminAsync()).PostAsync($"{path}/confirm", null, Ct);
            var checkIn = await client.PostAsJsonAsync($"{path}/check-in", new { roomId = room.RoomIds[0] }, Ct);
            var checkOut = await client.PostAsync($"{path}/check-out", null, Ct);
            var finished = await client.GetFromJsonAsync<List<HotelBookingDto>>(
                $"/api/hotels/{room.HotelId}/bookings?status=CheckedOut", Ct);

            var listed = Assert.Single(list!);
            Assert.Equal((guest.Name, guest.Email), (listed.GuestName, listed.GuestEmail));
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, byMember.StatusCode);
            Assert.Equal(
                [HttpStatusCode.NoContent, HttpStatusCode.NoContent, HttpStatusCode.NoContent],
                [confirm.StatusCode, checkIn.StatusCode, checkOut.StatusCode]);
            // Guest contact data is gone once the stay is over.
            var done = Assert.Single(finished!);
            Assert.Equal((null, null), (done.GuestName, done.GuestEmail));
        }

        [Fact]
        public async Task MemberOfAnotherHotel_CannotTouchTheBooking()
        {
            var stranger = await Data.AddUserAsync();
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(await Data.AddHotelAsync(), stranger);
            var booking = await Data.AddBookingAsync(guest, room.Id, Today, Today.AddDays(2));
            var client = Fixture.CreateClientFor(stranger);
            var path = $"/api/bookings/{booking.Id}";

            HttpResponseMessage[] responses =
            [
                await client.GetAsync($"/api/hotels/{room.HotelId}/bookings", Ct),
                await client.GetAsync(path, Ct),
                await client.PostAsync($"{path}/cancel", null, Ct),
                await client.PostAsync($"{path}/confirm", null, Ct),
                await client.PostAsJsonAsync($"{path}/check-in", new { roomId = room.RoomIds[0] }, Ct),
                await client.PostAsync($"{path}/check-out", null, Ct)
            ];

            Assert.All(responses, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
            Assert.Equal(Status.Pending, (await LoadBookingAsync(booking.Id)).Status);
        }

        [Theory]
        [InlineData("Renamed", "Main street 1", "Lviv", null, HotelStatus.PendingReview)]
        [InlineData("Test Hotel", "Other street 9", "Lviv", null, HotelStatus.PendingReview)]
        [InlineData("Test Hotel", "Main street 1", "Kyiv", null, HotelStatus.PendingReview)]
        [InlineData("Test Hotel", "Main street 1", "Lviv", "Now with a pool", HotelStatus.PendingReview)]
        [InlineData("Test Hotel", "Main street 1", "Lviv", null, HotelStatus.Active)]
        public async Task UpdateHotel_ChangingWhatThePublicReads_SendsItBackToReview(
            string name, string address, string city, string? description, HotelStatus expected)
        {
            var owner = await Data.AddUserAsync();
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, owner);

            var response = await Fixture.CreateClientFor(owner).PutAsJsonAsync(
                $"/api/hotels/{hotel}", new { name, address, city, description }, Ct);
            var stored = await Fixture.WithDbAsync(context => context.Hotels.SingleAsync(h => h.Id == hotel, Ct));

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(expected, stored.Status);
        }

        [Fact]
        public async Task CreateHotel_TooManyWaitingForReview_ReturnsConflictAlsoInParallel()
        {
            var partner = Fixture.CreateClientFor(await Data.AddUserAsync());

            var results = await RunInParallelAsync(Enumerable.Range(0, 8).Select<int, Func<Task<HttpStatusCode>>>(
                i => async () => (await partner.PostAsJsonAsync("/api/hotels", HotelBody($"Mine {i}"), Ct)).StatusCode));

            Assert.Equal(5, results.Count(code => code == HttpStatusCode.Created));
            Assert.Equal(3, results.Count(code => code == HttpStatusCode.Conflict));
        }

        [Theory]
        [InlineData(Status.Pending)]
        [InlineData(Status.Confirmed)]
        public async Task Member_CancelsAGuestBooking_AndTheRoomIsFreedOnce(Status status)
        {
            var member = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(room.HotelId, member, MemberRole.Manager);
            var booking = await Data.AddBookingAsync(
                await Data.AddUserAsync(), room.Id, Today.AddDays(2), Today.AddDays(3), status);

            var response = await Fixture.CreateClientFor(member).PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);
            var night = await Fixture.WithDbAsync(context => context.InventoryDays.SingleAsync(d => d.RoomTypeId == room.Id, Ct));

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal((0, 0), (night.Booked, night.Held));
        }

        [Fact]
        public async Task NotPublishedHotel_IsListedOnlyForThoseWhoMaySeeIt()
        {
            var member = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(room.HotelId, member);
            await Fixture.WithDbAsync(context => context.Hotels
                .Where(h => h.Id == room.HotelId)
                .ExecuteUpdateAsync(set => set.SetProperty(h => h.Status, HotelStatus.PendingReview), Ct));
            var stranger = Fixture.CreateClientFor(await Data.AddUserAsync());
            var types = $"/api/roomtypes?hotelId={room.HotelId}";

            var byMember = await Fixture.CreateClientFor(member).GetFromJsonAsync<List<object>>(types, Ct);
            var byStranger = await stranger.GetFromJsonAsync<List<object>>(types, Ct);
            var queue = await stranger.GetFromJsonAsync<List<object>>("/api/hotels?status=PendingReview", Ct);

            Assert.Single(byMember!);
            Assert.Empty(byStranger!);
            Assert.Empty(queue!);
        }
    }
}
