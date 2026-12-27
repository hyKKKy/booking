using System.Net;
using System.Net.Http.Json;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Audit;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    // The trail of who changed what, and the limits and re-reviews that go with the same hardening.
    public class AuditTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private Task<List<AuditEntry>> EntriesAsync() =>
            Fixture.WithDbAsync(context => context.AuditEntries.AsNoTracking().OrderBy(e => e.At).ToListAsync(Ct));

        [Fact]
        public async Task ABookingsLifeLeavesATrailWithTheActorAndTheStatusChange()
        {
            var owner = await Data.AddUserAsync();
            var guest = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(room.HotelId, owner);
            var booking = await Data.AddBookingAsync(guest, room.Id, Today, Today.AddDays(2));
            var path = $"/api/bookings/{booking.Id}";

            await Fixture.CreateClientFor(admin).PostAsync($"{path}/confirm", null, Ct);
            var ownerClient = Fixture.CreateClientFor(owner);
            await ownerClient.PostAsJsonAsync($"{path}/check-in", new { roomId = room.RoomIds[0] }, Ct);
            await ownerClient.PostAsync($"{path}/check-out", null, Ct);

            var entries = await EntriesAsync();
            Assert.Equal(
                [
                    (AuditActions.BookingConfirmed, admin.Id, "Pending -> Confirmed"),
                    (AuditActions.BookingCheckedIn, owner.Id, "Confirmed -> CheckedIn"),
                    (AuditActions.BookingCheckedOut, owner.Id, "CheckedIn -> CheckedOut")
                ],
                entries.Select(e => (e.Action, e.ActorUserId!.Value, e.Details!)));
            Assert.All(entries, e => Assert.Equal((AuditTargets.Booking, booking.Id, room.HotelId), (e.TargetType, e.TargetId, e.HotelId!.Value)));
        }

        [Fact]
        public async Task AGuestsCancellationIsRecordedUnderTheGuest_AndARefusedOneLeavesNothing()
        {
            var guest = await Data.AddUserAsync();
            var other = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(7));

            var refused = await Fixture.CreateClientFor(other).PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);
            var before = await EntriesAsync();
            var cancelled = await Fixture.CreateClientFor(guest).PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);

            Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
            Assert.Empty(before);
            Assert.Equal(HttpStatusCode.NoContent, cancelled.StatusCode);
            var entry = Assert.Single(await EntriesAsync());
            Assert.Equal((AuditActions.BookingCancelled, guest.Id), (entry.Action, entry.ActorUserId!.Value));
        }

        [Fact]
        public async Task HotelAndModerationChangesAreRecorded_WithFieldNamesOnly()
        {
            var partner = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var partnerClient = Fixture.CreateClientFor(partner);
            var adminClient = Fixture.CreateClientFor(admin);

            var created = await partnerClient.PostAsJsonAsync(
                "/api/hotels", new { name = "Secret Name", address = "Main street 1", city = "Lviv" }, Ct);
            var hotelId = (await created.Content.ReadFromJsonAsync<booking.DTOs.Hotels.HotelDto>(Ct))!.Id;
            await adminClient.PostAsync($"/api/hotels/{hotelId}/approve", null, Ct);
            await partnerClient.PutAsJsonAsync(
                $"/api/hotels/{hotelId}",
                new { name = "Secret Name", address = "Main street 1", city = "Lviv", description = "Private words" }, Ct);

            var entries = await EntriesAsync();
            // Both changes of one request share a moment, so the order within it is not defined.
            Assert.Equal(
                [AuditActions.HotelApproved, AuditActions.HotelCreated, AuditActions.HotelReturnedToReview, AuditActions.HotelUpdated],
                entries.Select(e => e.Action).Order(StringComparer.Ordinal));
            Assert.Equal("description", entries.Single(e => e.Action == AuditActions.HotelUpdated).Details);
            Assert.DoesNotContain(entries, e => (e.Details ?? "").Contains("Private") || (e.Details ?? "").Contains("Secret"));
        }

        [Fact]
        public async Task PriceChangesTeamChangesAndPasswordChangesAreRecorded()
        {
            var owner = await Data.AddUserAsync();
            var member = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(room.HotelId, owner);
            await Data.AddMemberAsync(room.HotelId, member, MemberRole.Manager);
            var client = Fixture.CreateClientFor(owner);
            var from = Today.AddDays(10);

            await client.PutAsJsonAsync($"/api/roomtypes/{room.Id}/prices", new { from, to = from.AddDays(3), price = 150m }, Ct);
            await client.DeleteAsync(
                $"/api/roomtypes/{room.Id}/prices?from={from:yyyy-MM-dd}&to={from.AddDays(1):yyyy-MM-dd}", Ct);
            await client.DeleteAsync($"/api/hotels/{room.HotelId}/members/{member.Id}", Ct);

            var entries = await EntriesAsync();
            Assert.Equal(
                [AuditActions.PricesSet, AuditActions.PricesRemoved, AuditActions.MemberRemoved],
                entries.Select(e => e.Action));
            Assert.All(entries, e => Assert.Equal((owner.Id, room.HotelId), (e.ActorUserId!.Value, e.HotelId!.Value)));
            Assert.Equal(member.Id, entries[2].TargetId);
        }

        [Fact]
        public async Task AHotelsTrailNamesItsTeamOnly()
        {
            var owner = await Data.AddUserAsync();
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(room.HotelId, owner);
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5), Today.AddDays(7));
            await Fixture.CreateClientFor(guest).PostAsync($"/api/bookings/{booking.Id}/cancel", null, Ct);
            var from = Today.AddDays(10);
            var ownerClient = Fixture.CreateClientFor(owner);
            await ownerClient.PutAsJsonAsync($"/api/roomtypes/{room.Id}/prices", new { from, to = from.AddDays(1), price = 150m }, Ct);
            var path = $"/api/hotels/{room.HotelId}/audit";

            var trail = await ownerClient.GetFromJsonAsync<List<AuditEntryDto>>(path, Ct);
            var byGuest = await ownerClient.GetFromJsonAsync<List<AuditEntryDto>>($"{path}?actorUserId={guest.Id}", Ct);
            var forAdmin = await Fixture.CreateClientFor(await Data.AddAdminAsync())
                .GetFromJsonAsync<List<AuditEntryDto>>($"/api/audit?actorUserId={guest.Id}", Ct);

            var cancelled = Assert.Single(trail!, e => e.Action == AuditActions.BookingCancelled);
            Assert.Null(cancelled.ActorUserId);
            Assert.Null(cancelled.ActorName);
            var priced = Assert.Single(trail!, e => e.Action == AuditActions.PricesSet);
            Assert.Equal((owner.Id, owner.Name), (priced.ActorUserId!.Value, priced.ActorName));
            Assert.Empty(byGuest!);
            Assert.Equal(guest.Id, Assert.Single(forAdmin!).ActorUserId);
        }

        [Fact]
        public async Task DateFiltersAcceptAnyOffset()
        {
            var admin = Fixture.CreateClientFor(await Data.AddAdminAsync());

            var response = await admin.GetAsync("/api/audit?from=2026-12-01T00:00:00%2B02:00&to=2030-01-01T00:00:00-05:00", Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task OwnersReadTheirHotelsTrail_OthersDoNot_AdminsReadEverything()
        {
            var owner = await Data.AddUserAsync();
            var manager = await Data.AddUserAsync();
            var stranger = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var mine = await Data.AddRoomTypeAsync();
            var theirs = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(mine.HotelId, owner);
            await Data.AddMemberAsync(mine.HotelId, manager, MemberRole.Manager);
            await Data.AddMemberAsync(theirs.HotelId, stranger);
            var from = Today.AddDays(10);
            await Fixture.CreateClientFor(owner).PutAsJsonAsync(
                $"/api/roomtypes/{mine.Id}/prices", new { from, to = from.AddDays(2), price = 120m }, Ct);
            await Fixture.CreateClientFor(stranger).PutAsJsonAsync(
                $"/api/roomtypes/{theirs.Id}/prices", new { from, to = from.AddDays(2), price = 120m }, Ct);

            var ownerList = await Fixture.CreateClientFor(owner)
                .GetFromJsonAsync<List<AuditEntryDto>>($"/api/hotels/{mine.HotelId}/audit", Ct);
            var forged = await Fixture.CreateClientFor(owner)
                .GetFromJsonAsync<List<AuditEntryDto>>($"/api/hotels/{mine.HotelId}/audit?hotelId={theirs.HotelId}", Ct);
            var byManager = await Fixture.CreateClientFor(manager).GetAsync($"/api/hotels/{mine.HotelId}/audit", Ct);
            var byStranger = await Fixture.CreateClientFor(stranger).GetAsync($"/api/hotels/{mine.HotelId}/audit", Ct);
            var anonymous = await Fixture.CreateAnonymousClient().GetAsync($"/api/hotels/{mine.HotelId}/audit", Ct);
            var allByOwner = await Fixture.CreateClientFor(owner).GetAsync("/api/audit", Ct);
            var allByAdmin = await Fixture.CreateClientFor(admin).GetFromJsonAsync<List<AuditEntryDto>>("/api/audit", Ct);

            var entry = Assert.Single(ownerList!);
            Assert.Equal((mine.HotelId, owner.Id, owner.Name), (entry.HotelId, entry.ActorUserId, entry.ActorName));
            Assert.Equal(mine.HotelId, Assert.Single(forged!).HotelId);
            Assert.Equal(HttpStatusCode.Forbidden, byManager.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, allByOwner.StatusCode);
            Assert.Equal(2, allByAdmin!.Count);
        }

        [Fact]
        public async Task AFilterNarrowsTheListNewestFirst()
        {
            var owner = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var room = await Data.AddRoomTypeAsync();
            await Data.AddMemberAsync(room.HotelId, owner);
            var client = Fixture.CreateClientFor(owner);
            var from = Today.AddDays(10);
            await client.PutAsJsonAsync($"/api/roomtypes/{room.Id}/prices", new { from, to = from.AddDays(2), price = 120m }, Ct);
            Fixture.Time.Advance(TimeSpan.FromMinutes(1));
            await client.DeleteAsync(
                $"/api/roomtypes/{room.Id}/prices?from={from:yyyy-MM-dd}&to={from.AddDays(1):yyyy-MM-dd}", Ct);

            var adminClient = Fixture.CreateClientFor(admin);
            var all = await adminClient.GetFromJsonAsync<List<AuditEntryDto>>("/api/audit", Ct);
            var removed = await adminClient.GetFromJsonAsync<List<AuditEntryDto>>(
                $"/api/audit?action={AuditActions.PricesRemoved}", Ct);

            Assert.Equal([AuditActions.PricesRemoved, AuditActions.PricesSet], all!.Select(e => e.Action));
            Assert.Equal(AuditActions.PricesRemoved, Assert.Single(removed!).Action);
        }

        [Fact]
        public async Task AnApprovedHotelGoesBackToReview_WhenARoomTypesNameOrDescriptionChanges_ButNotItsPrice()
        {
            var owner = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(basePrice: 100m);
            await Data.AddMemberAsync(room.HotelId, owner);
            var client = Fixture.CreateClientFor(owner);
            var name = await Fixture.WithDbAsync(c => c.RoomTypes.Where(rt => rt.Id == room.Id).Select(rt => rt.Name).SingleAsync(Ct));

            var price = await client.PutAsJsonAsync(
                $"/api/roomtypes/{room.Id}", new { name, capacity = 2, basePrice = 120m, description = (string?)null }, Ct);
            var afterPrice = await HotelStatusAsync(room.HotelId);
            var renamed = await client.PutAsJsonAsync(
                $"/api/roomtypes/{room.Id}", new { name = "Deluxe", capacity = 2, basePrice = 120m, description = (string?)null }, Ct);

            Assert.Equal(HttpStatusCode.NoContent, price.StatusCode);
            Assert.Equal(HotelStatus.Active, afterPrice);
            Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
            Assert.Equal(HotelStatus.PendingReview, await HotelStatusAsync(room.HotelId));
        }

        [Fact]
        public async Task ARoomTypeOrRoomBeyondTheHotelsLimitIsRefused()
        {
            var owner = await Data.AddUserAsync();
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, owner);
            await Fixture.WithDbAsync(async context =>
            {
                for (int i = 0; i < booking.Common.RoomTypeLimits.PerHotelMax; i++)
                {
                    context.RoomTypes.Add(new RoomType { Name = $"Type {i}", Capacity = 2, BasePrice = 50m, HotelId = hotel });
                }

                await context.SaveChangesAsync(Ct);
            });

            var response = await Fixture.CreateClientFor(owner).PostAsJsonAsync(
                "/api/roomtypes", new { name = "One too many", capacity = 2, basePrice = 50m, hotelId = hotel }, Ct);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Fact]
        public async Task TheWebhookIsRateLimitedPerClient()
        {
            var client = Fixture.CreateCustomClient(new Dictionary<string, string?> { ["RateLimiting:WebhookPerMinute"] = "3" });
            var codes = new List<HttpStatusCode>();
            for (int i = 0; i < 5; i++)
            {
                codes.Add((await client.PostAsync("/api/payments/webhooks/fake", new StringContent("{}"), Ct)).StatusCode);
            }

            Assert.Equal([HttpStatusCode.TooManyRequests, HttpStatusCode.TooManyRequests], codes.TakeLast(2));
            Assert.DoesNotContain(HttpStatusCode.TooManyRequests, codes.Take(3));
        }

        private Task<HotelStatus> HotelStatusAsync(Guid hotelId) =>
            Fixture.WithDbAsync(context => context.Hotels.Where(h => h.Id == hotelId).Select(h => h.Status).SingleAsync(Ct));
    }
}
