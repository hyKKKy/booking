using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Bookings;
using booking.DTOs.Hotels;
using booking.DTOs.Rooms;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;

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
            var confirm = await client.PostAsync($"{path}/confirm", null, Ct);
            var checkIn = await client.PostAsJsonAsync($"{path}/check-in", new { roomId = room.RoomIds[0] }, Ct);
            var checkOut = await client.PostAsync($"{path}/check-out", null, Ct);
            var finished = await client.GetFromJsonAsync<List<HotelBookingDto>>(
                $"/api/hotels/{room.HotelId}/bookings?status=CheckedOut", Ct);

            var listed = Assert.Single(list!);
            Assert.Equal((guest.Name, guest.Email), (listed.GuestName, listed.GuestEmail));
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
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
    }
}
