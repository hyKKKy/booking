using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Reviews;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Audit;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    public class ReviewTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task<(Entities.User Guest, Entities.Booking Booking, RoomTypeSeed Room)> StayAsync(
            Status status = Status.CheckedOut)
        {
            var guest = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(-3), Today.AddDays(-1), status);
            return (guest, booking, room);
        }

        private static Task<HttpResponseMessage> ReviewAsync(HttpClient client, Guid booking, int rating, string? comment = null) =>
            client.PostAsJsonAsync($"/api/bookings/{booking}/review", new { rating, comment }, Ct);

        [Fact]
        public async Task AGuestReviewsACompletedStayOnce_AndItShowsUnderTheHotelWithTheFirstNameOnly()
        {
            var (guest, booking, room) = await StayAsync();
            await Fixture.WithDbAsync(async c =>
            {
                var user = await c.Users.SingleAsync(u => u.Id == guest.Id, Ct);
                user.Name = "Olena Kovalenko";
                await c.SaveChangesAsync(Ct);
            });
            var client = Fixture.CreateClientFor(guest);

            var created = await ReviewAsync(client, booking.Id, 4, "  Quiet and clean  ");
            var again = await ReviewAsync(client, booking.Id, 5);
            var mine = await client.GetFromJsonAsync<ReviewDto>($"/api/bookings/{booking.Id}/review", Ct);
            var publicList = await Fixture.CreateAnonymousClient()
                .GetFromJsonAsync<List<ReviewDto>>($"/api/hotels/{room.HotelId}/reviews", Ct);
            var summary = await Fixture.CreateAnonymousClient()
                .GetFromJsonAsync<ReviewSummaryDto>($"/api/hotels/{room.HotelId}/reviews/summary", Ct);

            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
            Assert.Equal(("Olena", 4), (mine!.AuthorName, mine.Rating));
            var item = Assert.Single(publicList!);
            Assert.Equal(("Olena", "Quiet and clean"), (item.AuthorName, item.Comment));
            Assert.Equal((1, 4.0m), (summary!.Count, summary.Average));
            Assert.Contains(await Fixture.WithDbAsync(c => c.AuditEntries.ToListAsync(Ct)), e => e.Action == AuditActions.ReviewCreated);
        }

        [Theory]
        [InlineData(MemberRole.Owner)]
        [InlineData(MemberRole.Manager)]
        public async Task TheHotelsTeamCannotReviewItsOwnHotel(MemberRole role)
        {
            var (guest, booking, room) = await StayAsync();
            await Data.AddMemberAsync(room.HotelId, guest, role);

            var response = await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 5);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            Assert.False(await Fixture.WithDbAsync(c => c.Reviews.AnyAsync(Ct)));
        }

        [Fact]
        public async Task LeavingTheTeamDoesNotAllowReviewingTheHotel()
        {
            var (guest, booking, room) = await StayAsync();
            var owner = await Data.AddUserAsync();
            await Data.AddMemberAsync(room.HotelId, owner);
            await Data.AddMemberAsync(room.HotelId, guest, MemberRole.Manager);
            await Fixture.CreateClientFor(owner).DeleteAsync($"/api/hotels/{room.HotelId}/members/{guest.Id}", Ct);

            var response = await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 5);

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Theory]
        [InlineData(Status.Confirmed)]
        [InlineData(Status.CheckedIn)]
        [InlineData(Status.Cancelled)]
        public async Task OnlyACompletedStayCanBeReviewed(Status status)
        {
            var (guest, booking, _) = await StayAsync(status);

            var response = await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 5);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }

        [Fact]
        public async Task ANonGuestAnonymousOrInvalidRequestIsRefused()
        {
            var (guest, booking, _) = await StayAsync();
            var other = await Data.AddUserAsync();

            var byOther = await ReviewAsync(Fixture.CreateClientFor(other), booking.Id, 5);
            var anonymous = await ReviewAsync(Fixture.CreateAnonymousClient(), booking.Id, 5);
            var zero = await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 0);
            var six = await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 6);
            var tooLong = await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 3, new string('x', 1001));
            var readByOther = await Fixture.CreateClientFor(other).GetAsync($"/api/bookings/{booking.Id}/review", Ct);

            Assert.Equal(HttpStatusCode.NotFound, byOther.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.All([zero, six, tooLong], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
            Assert.Equal(HttpStatusCode.NotFound, readByOther.StatusCode);
        }

        [Fact]
        public async Task TwoRequestsAtOnce_StoreOneReview()
        {
            var (guest, booking, room) = await StayAsync();
            var client = Fixture.CreateClientFor(guest);

            var results = await RunInParallelAsync(Enumerable.Range(0, 6).Select<int, Func<Task<HttpStatusCode>>>(
                _ => async () => (await ReviewAsync(client, booking.Id, 5)).StatusCode));

            Assert.Equal(1, results.Count(r => r == HttpStatusCode.Created));
            Assert.Equal(1, await Fixture.WithDbAsync(c => c.Reviews.CountAsync(r => r.HotelId == room.HotelId, Ct)));
        }

        [Fact]
        public async Task AnAdminCanHideAndRestoreAReview_AndOthersCannot()
        {
            var (guest, booking, room) = await StayAsync();
            await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 2, "Too noisy");
            var id = (await Fixture.CreateClientFor(guest).GetFromJsonAsync<ReviewDto>($"/api/bookings/{booking.Id}/review", Ct))!.Id;
            var admin = Fixture.CreateClientFor(await Data.AddAdminAsync());
            var anonymous = Fixture.CreateAnonymousClient();

            var byGuest = await Fixture.CreateClientFor(guest).PostAsync($"/api/reviews/{id}/hide", null, Ct);
            var hide = await admin.PostAsync($"/api/reviews/{id}/hide", null, Ct);
            var hideAgain = await admin.PostAsync($"/api/reviews/{id}/hide", null, Ct);
            var whileHidden = await anonymous.GetFromJsonAsync<List<ReviewDto>>($"/api/hotels/{room.HotelId}/reviews", Ct);
            var summaryHidden = await anonymous.GetFromJsonAsync<ReviewSummaryDto>($"/api/hotels/{room.HotelId}/reviews/summary", Ct);
            var restore = await admin.PostAsync($"/api/reviews/{id}/restore", null, Ct);
            var afterRestore = await anonymous.GetFromJsonAsync<List<ReviewDto>>($"/api/hotels/{room.HotelId}/reviews", Ct);

            Assert.Equal(HttpStatusCode.Forbidden, byGuest.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, hide.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, hideAgain.StatusCode);
            Assert.Empty(whileHidden!);
            Assert.Equal((0, (decimal?)null), (summaryHidden!.Count, summaryHidden.Average));
            Assert.Equal(HttpStatusCode.NoContent, restore.StatusCode);
            Assert.Single(afterRestore!);
        }

        [Fact]
        public async Task ReviewsOfAHotelTheOpenPublicCannotSee_AreHiddenFromThem()
        {
            var (guest, booking, room) = await StayAsync();
            var owner = await Data.AddUserAsync();
            await Data.AddMemberAsync(room.HotelId, owner);
            await ReviewAsync(Fixture.CreateClientFor(guest), booking.Id, 5);
            await Fixture.WithDbAsync(async c =>
            {
                var hotel = await c.Hotels.SingleAsync(h => h.Id == room.HotelId, Ct);
                hotel.Status = HotelStatus.Suspended;
                await c.SaveChangesAsync(Ct);
            });

            var anonymous = await Fixture.CreateAnonymousClient().GetAsync($"/api/hotels/{room.HotelId}/reviews", Ct);
            var byOwner = await Fixture.CreateClientFor(owner).GetAsync($"/api/hotels/{room.HotelId}/reviews", Ct);
            var missing = await Fixture.CreateAnonymousClient().GetAsync($"/api/hotels/{Guid.NewGuid()}/reviews/summary", Ct);

            Assert.Equal(HttpStatusCode.NotFound, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.OK, byOwner.StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        }
    }
}
