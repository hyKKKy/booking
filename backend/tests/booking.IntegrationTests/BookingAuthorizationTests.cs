using System.Net;
using System.Net.Http.Json;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    // Authorization matrix of the booking endpoints: who gets 401, 403, 404 or success.
    public class BookingAuthorizationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        public enum Caller
        {
            Anonymous,
            Stranger, // a signed-in user who does not own the booking
            Owner,
            Admin
        }

        public enum Endpoint
        {
            Create,
            ListMine,
            GetById,
            Cancel,
            Confirm
        }

        public static TheoryData<Endpoint, Caller, HttpStatusCode> Matrix => new()
        {
            { Endpoint.Create, Caller.Anonymous, HttpStatusCode.Unauthorized },
            { Endpoint.Create, Caller.Stranger, HttpStatusCode.Created },
            { Endpoint.Create, Caller.Owner, HttpStatusCode.Created },
            { Endpoint.Create, Caller.Admin, HttpStatusCode.Created },

            { Endpoint.ListMine, Caller.Anonymous, HttpStatusCode.Unauthorized },
            { Endpoint.ListMine, Caller.Stranger, HttpStatusCode.OK },
            { Endpoint.ListMine, Caller.Owner, HttpStatusCode.OK },
            { Endpoint.ListMine, Caller.Admin, HttpStatusCode.OK },

            { Endpoint.GetById, Caller.Anonymous, HttpStatusCode.Unauthorized },
            { Endpoint.GetById, Caller.Stranger, HttpStatusCode.NotFound },
            { Endpoint.GetById, Caller.Owner, HttpStatusCode.OK },
            { Endpoint.GetById, Caller.Admin, HttpStatusCode.OK },

            { Endpoint.Cancel, Caller.Anonymous, HttpStatusCode.Unauthorized },
            { Endpoint.Cancel, Caller.Stranger, HttpStatusCode.NotFound },
            { Endpoint.Cancel, Caller.Owner, HttpStatusCode.NoContent },
            { Endpoint.Cancel, Caller.Admin, HttpStatusCode.NoContent },

            { Endpoint.Confirm, Caller.Anonymous, HttpStatusCode.Unauthorized },
            { Endpoint.Confirm, Caller.Stranger, HttpStatusCode.Forbidden },
            { Endpoint.Confirm, Caller.Owner, HttpStatusCode.Forbidden },
            { Endpoint.Confirm, Caller.Admin, HttpStatusCode.NoContent },
        };

        [Theory]
        [MemberData(nameof(Matrix))]
        public async Task BookingEndpoint_ByCaller_ReturnsExpectedStatus(Endpoint endpoint, Caller caller, HttpStatusCode expected)
        {
            var owner = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 2);
            var booking = await Data.AddBookingAsync(owner, room.Id, Today.AddDays(5), Today.AddDays(7));
            var client = caller switch
            {
                Caller.Anonymous => Fixture.CreateAnonymousClient(),
                Caller.Stranger => Fixture.CreateClientFor(await Data.AddUserAsync()),
                Caller.Owner => Fixture.CreateClientFor(owner),
                _ => Fixture.CreateClientFor(await Data.AddAdminAsync())
            };

            var response = endpoint switch
            {
                Endpoint.Create => await PostBookingAsync(client, room.Id, Today.AddDays(1), Today.AddDays(2)),
                Endpoint.ListMine => await client.GetAsync("/api/bookings/my", Ct),
                Endpoint.GetById => await client.GetAsync($"/api/bookings/{booking.Id}", Ct),
                Endpoint.Cancel => await client.PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct),
                _ => await client.PostAsync($"/api/bookings/{booking.Id}/confirm", null, Ct)
            };

            Assert.Equal(expected, response.StatusCode);
        }

        [Theory]
        [InlineData(Endpoint.Cancel)]
        [InlineData(Endpoint.Confirm)]
        public async Task BookingEndpoint_RejectedCaller_LeavesBookingUnchanged(Endpoint endpoint)
        {
            var owner = await Data.AddUserAsync();
            var stranger = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(owner, room.Id, Today.AddDays(5), Today.AddDays(7));
            var client = Fixture.CreateClientFor(stranger);

            var response = await client.PostAsync(
                $"/api/bookings/{booking.Id}/{endpoint.ToString().ToLowerInvariant()}", null, Ct);

            Assert.Equal(
                endpoint == Endpoint.Cancel ? HttpStatusCode.NotFound : HttpStatusCode.Forbidden,
                response.StatusCode);
            Assert.Equal(Status.Pending, (await LoadBookingAsync(booking.Id)).Status);
        }

        [Fact]
        public async Task ConfirmBooking_RegularUserAndUnknownId_ReturnsForbiddenNotNotFound()
        {
            var user = await Data.AddUserAsync();

            var response = await Fixture.CreateClientFor(user)
                .PostAsync($"/api/bookings/{Guid.NewGuid()}/confirm", null, Ct);

            // The role check comes first, so a non-admin cannot probe which ids exist.
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task ConfirmBooking_AdminAndUnknownId_ReturnsNotFound()
        {
            var admin = await Data.AddAdminAsync();

            var response = await Fixture.CreateClientFor(admin)
                .PostAsync($"/api/bookings/{Guid.NewGuid()}/confirm", null, Ct);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }

        [Fact]
        public async Task GetBooking_StrangerAndUnknownId_AreIndistinguishable()
        {
            var owner = await Data.AddUserAsync();
            var stranger = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(owner, room.Id, Today.AddDays(5), Today.AddDays(7));
            var client = Fixture.CreateClientFor(stranger);

            var foreign = await client.GetAsync($"/api/bookings/{booking.Id}", Ct);
            var unknown = await client.GetAsync($"/api/bookings/{Guid.NewGuid()}", Ct);

            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal(unknown.StatusCode, foreign.StatusCode);
        }

        [Fact]
        public async Task GetMyBookings_AdminSeesOnlyOwnBookings()
        {
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(7));

            var mine = await Fixture.CreateClientFor(admin)
                .GetFromJsonAsync<List<DTOs.Bookings.BookingDto>>("/api/bookings/my", Ct);

            Assert.Empty(mine!);
        }
    }
}
