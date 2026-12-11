using System.Net;
using System.Net.Http.Json;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    // PUT /api/rooms/{id} may not move a room out of a type that still needs it.
    public class RoomTypeChangeTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task<HttpStatusCode> MoveRoomAsync(Guid roomId, Guid targetRoomTypeId, string number = "M1")
        {
            var admin = await Data.AddAdminAsync();
            var response = await Fixture.CreateClientFor(admin).PutAsJsonAsync(
                $"/api/rooms/{roomId}", new { number, roomTypeId = targetRoomTypeId }, Ct);
            return response.StatusCode;
        }

        [Fact]
        public async Task MoveRoom_NoBookings_Succeeds()
        {
            var source = await Data.AddRoomTypeAsync(rooms: 1);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);

            Assert.Equal(HttpStatusCode.NoContent, await MoveRoomAsync(source.RoomIds[0], target.Id));
        }

        [Fact]
        public async Task MoveRoom_TypeStillHasEnoughRoomsForItsBookings_Succeeds()
        {
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 2);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(3), Today.AddDays(5));

            Assert.Equal(HttpStatusCode.NoContent, await MoveRoomAsync(source.RoomIds[0], target.Id));
        }

        [Fact]
        public async Task MoveRoom_TypeNeedsEveryRoomForItsBookings_ReturnsConflict()
        {
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 1);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(3), Today.AddDays(5));

            Assert.Equal(HttpStatusCode.Conflict, await MoveRoomAsync(source.RoomIds[0], target.Id));
        }

        [Fact]
        public async Task MoveRoom_BookingsDoNotOverlapInTime_Succeeds()
        {
            // Two back-to-back stays need one room at a time, so one of two rooms can leave.
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 2);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(3), Today.AddDays(5));
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(5), Today.AddDays(7));

            Assert.Equal(HttpStatusCode.NoContent, await MoveRoomAsync(source.RoomIds[0], target.Id));
        }

        [Fact]
        public async Task MoveRoom_RoomAssignedToActiveBooking_ReturnsConflict()
        {
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 2);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
            await Data.AddBookingAsync(
                guest, source.Id, Today.AddDays(3), Today.AddDays(5), Status.CheckedIn, source.RoomIds[0]);

            Assert.Equal(HttpStatusCode.Conflict, await MoveRoomAsync(source.RoomIds[0], target.Id));
        }

        [Theory]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedOut)]
        public async Task MoveRoom_OnlyInactiveBookings_Succeeds(Status status)
        {
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 1);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(3), Today.AddDays(5), status, source.RoomIds[0]);

            Assert.Equal(HttpStatusCode.NoContent, await MoveRoomAsync(source.RoomIds[0], target.Id));
        }

        [Fact]
        public async Task MoveRoom_BookingAlreadyEnded_DoesNotBlock()
        {
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 1);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(-5), Today.AddDays(-2), Status.Confirmed);

            Assert.Equal(HttpStatusCode.NoContent, await MoveRoomAsync(source.RoomIds[0], target.Id));
        }

        [Fact]
        public async Task MoveRoom_BookingEndsTodayOrTomorrow_BoundaryOfTheCheckOutDay()
        {
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 1);
            var target = await Data.AddRoomTypeAsync(rooms: 0, hotelId: source.HotelId);
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(-3), Today.AddDays(1), Status.Confirmed);

            var whileStillInHotel = await MoveRoomAsync(source.RoomIds[0], target.Id);
            Fixture.Time.Advance(TimeSpan.FromDays(1)); // checked out: the booking no longer needs the room
            var afterCheckOut = await MoveRoomAsync(source.RoomIds[0], target.Id);

            Assert.Equal(HttpStatusCode.Conflict, whileStillInHotel);
            Assert.Equal(HttpStatusCode.NoContent, afterCheckOut);
        }

        [Fact]
        public async Task RenameRoom_SameType_IsNotBlockedByBookings()
        {
            var guest = await Data.AddUserAsync();
            var source = await Data.AddRoomTypeAsync(rooms: 1);
            await Data.AddBookingAsync(guest, source.Id, Today.AddDays(3), Today.AddDays(5));

            Assert.Equal(HttpStatusCode.NoContent, await MoveRoomAsync(source.RoomIds[0], source.Id, "R9"));
        }
    }
}
