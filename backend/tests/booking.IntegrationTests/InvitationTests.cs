using System.Net;
using System.Net.Http.Json;
using booking.Common;
using booking.DTOs.Hotels;
using booking.DTOs.Invitations;
using booking.Entities;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    // Nobody is put into a team: an owner invites, and the invited person accepts.
    public class InvitationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task<(Guid Hotel, User Owner, HttpClient Client)> OwnedHotelAsync()
        {
            var owner = await Data.AddUserAsync();
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, owner);
            return (hotel, owner, Fixture.CreateClientFor(owner));
        }

        private static Task<HttpResponseMessage> InviteAsync(HttpClient client, Guid hotel, string email, object role) =>
            client.PostAsJsonAsync($"/api/hotels/{hotel}/invitations", new { email, role }, Ct);

        private static async Task<CreatedInvitationDto> InvitedAsync(
            HttpClient client, Guid hotel, string email, string role = "Manager")
        {
            var response = await InviteAsync(client, hotel, email, role);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<CreatedInvitationDto>(Ct))!;
        }

        private static Task<HttpResponseMessage> PreviewAsync(HttpClient client, string token) =>
            client.PostAsJsonAsync("/api/invitations/preview", new { token }, Ct);

        private static Task<HttpResponseMessage> AcceptAsync(HttpClient client, string token) =>
            client.PostAsJsonAsync("/api/invitations/accept", new { token }, Ct);

        private Task<MemberRole?> RoleOfAsync(Guid hotel, User user) =>
            Fixture.WithDbAsync(context => context.HotelMembers
                .Where(m => m.HotelId == hotel && m.UserId == user.Id)
                .Select(m => (MemberRole?)m.Role)
                .FirstOrDefaultAsync(Ct));

        [Fact]
        public async Task InvitedPerson_BecomesAMemberOnlyByAccepting()
        {
            var (hotel, _, owner) = await OwnedHotelAsync();
            var user = await Data.AddUserAsync();
            var client = Fixture.CreateClientFor(user);

            var invitation = await InvitedAsync(owner, hotel, user.Email!.ToUpperInvariant());
            var before = await RoleOfAsync(hotel, user);
            var preview = await (await PreviewAsync(client, invitation.Token))
                .Content.ReadFromJsonAsync<InvitationPreviewDto>(Ct);
            var accepted = await AcceptAsync(client, invitation.Token);
            var again = await AcceptAsync(client, invitation.Token);

            Assert.Null(before);
            Assert.Equal("Test Hotel", preview!.HotelName);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            Assert.Equal(hotel, (await accepted.Content.ReadFromJsonAsync<AcceptedInvitationDto>(Ct))!.HotelId);
            Assert.Equal(MemberRole.Manager, await RoleOfAsync(hotel, user));
            Assert.Equal(HttpStatusCode.NotFound, again.StatusCode);
        }

        [Fact]
        public async Task KnownAndUnknownEmails_AreAnsweredAlike()
        {
            var (hotel, _, owner) = await OwnedHotelAsync();
            var user = await Data.AddUserAsync();

            var known = await InviteAsync(owner, hotel, user.Email!, "Manager");
            var unknown = await InviteAsync(owner, hotel, "nobody@example.test", "Manager");

            Assert.Equal(HttpStatusCode.Created, known.StatusCode);
            Assert.Equal(HttpStatusCode.Created, unknown.StatusCode);
        }

        [Fact]
        public async Task TheLinkAlone_IsNotEnough_AndNeitherIsTheAccount()
        {
            var (hotel, _, owner) = await OwnedHotelAsync();
            var invited = await Data.AddUserAsync();
            var other = await Data.AddUserAsync();
            var invitation = await InvitedAsync(owner, hotel, invited.Email!, "Owner");
            var asOther = Fixture.CreateClientFor(other);
            var asInvited = Fixture.CreateClientFor(invited);

            // Someone else who got hold of the link.
            Assert.Equal(HttpStatusCode.NotFound, (await PreviewAsync(asOther, invitation.Token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(asOther, invitation.Token)).StatusCode);
            // The right account without the link: an unverified email proves nothing.
            Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(asInvited, new string('0', 64))).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await AcceptAsync(Fixture.CreateAnonymousClient(), invitation.Token)).StatusCode);
            Assert.Null(await RoleOfAsync(hotel, other));
            Assert.Null(await RoleOfAsync(hotel, invited));
        }

        [Fact]
        public async Task ExpiredRevokedAndReplacedInvitations_CannotBeAccepted()
        {
            var (hotel, _, owner) = await OwnedHotelAsync();
            var user = await Data.AddUserAsync();

            var replaced = await InvitedAsync(owner, hotel, user.Email!);
            var revoked = await InvitedAsync(owner, hotel, user.Email!);
            Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(Fixture.CreateClientFor(user), replaced.Token)).StatusCode);
            var path = $"/api/hotels/{hotel}/invitations/{revoked.Id}";
            Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await owner.DeleteAsync(path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await AcceptAsync(Fixture.CreateClientFor(user), revoked.Token)).StatusCode);

            var expired = await InvitedAsync(owner, hotel, user.Email!);
            Fixture.Time.Advance(TimeSpan.FromDays(InvitationLimits.LifetimeDays));
            var late = await AcceptAsync(Fixture.CreateClientFor(user), expired.Token);
            var list = await Fixture.CreateClientFor(await Data.AddAdminAsync())
                .GetFromJsonAsync<List<InvitationDto>>($"/api/hotels/{hotel}/invitations", Ct);

            Assert.Equal(HttpStatusCode.NotFound, late.StatusCode);
            Assert.Empty(list!);
            Assert.Null(await RoleOfAsync(hotel, user));
        }

        [Fact]
        public async Task RemovedOwner_CannotReturnThroughAnInvitationTheyLeftBehind()
        {
            var (hotel, _, owner) = await OwnedHotelAsync();
            var partner = await Data.AddUserAsync();
            await Data.AddMemberAsync(hotel, partner);
            var spare = await Data.AddUserAsync();
            var invitation = await InvitedAsync(Fixture.CreateClientFor(partner), hotel, spare.Email!, "Owner");

            await owner.DeleteAsync($"/api/hotels/{hotel}/members/{partner.Id}", Ct);
            var accepted = await AcceptAsync(Fixture.CreateClientFor(spare), invitation.Token);

            Assert.Equal(HttpStatusCode.NotFound, accepted.StatusCode);
            Assert.Null(await RoleOfAsync(hotel, spare));
        }

        [Fact]
        public async Task ManagersAndStrangers_CannotWorkWithInvitations()
        {
            var (hotel, _, owner) = await OwnedHotelAsync();
            var invitation = await InvitedAsync(owner, hotel, "someone@example.test");
            var manager = await Data.AddUserAsync();
            await Data.AddMemberAsync(hotel, manager, MemberRole.Manager);
            var asManager = Fixture.CreateClientFor(manager);
            var asStranger = Fixture.CreateClientFor(await Data.AddUserAsync());
            var path = $"/api/hotels/{hotel}/invitations";

            Assert.Equal(HttpStatusCode.Forbidden, (await asManager.GetAsync(path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await InviteAsync(asManager, hotel, "a@example.test", "Owner")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await asManager.DeleteAsync($"{path}/{invitation.Id}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await asStranger.GetAsync(path, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await InviteAsync(asStranger, hotel, "a@example.test", "Owner")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await asStranger.DeleteAsync($"{path}/{invitation.Id}", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await Fixture.CreateAnonymousClient().GetAsync(path, Ct)).StatusCode);

            // An owner of another hotel cannot reach this invitation through their own.
            var (otherHotel, _, otherOwner) = await OwnedHotelAsync();
            var foreign = await otherOwner.DeleteAsync($"/api/hotels/{otherHotel}/invitations/{invitation.Id}", Ct);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        }

        [Theory]
        [InlineData("Guest")]
        [InlineData(7)]
        public async Task UnknownRole_ReturnsBadRequest(object role)
        {
            var (hotel, _, owner) = await OwnedHotelAsync();

            var response = await InviteAsync(owner, hotel, "someone@example.test", role);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task ExistingMember_AndTooManyOpenInvitations_AreRefused()
        {
            var (hotel, ownerUser, owner) = await OwnedHotelAsync();

            var member = await InviteAsync(owner, hotel, ownerUser.Email!, "Manager");
            for (var i = 0; i < InvitationLimits.PendingPerHotelMax; i++)
            {
                await InvitedAsync(owner, hotel, $"person{i}@example.test");
            }
            var oneMore = await InviteAsync(owner, hotel, "last@example.test", "Manager");

            Assert.Equal(HttpStatusCode.Conflict, member.StatusCode);
            Assert.Equal(HttpStatusCode.Conflict, oneMore.StatusCode);
        }

        [Fact]
        public async Task AcceptingTwiceAtOnce_AddsOneMember()
        {
            for (var round = 0; round < 5; round++)
            {
                var (hotel, _, owner) = await OwnedHotelAsync();
                var user = await Data.AddUserAsync();
                var client = Fixture.CreateClientFor(user);
                var invitation = await InvitedAsync(owner, hotel, user.Email!);

                var results = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await AcceptAsync(client, invitation.Token)).StatusCode,
                    async () => (await AcceptAsync(client, invitation.Token)).StatusCode
                ]);

                Assert.Equal([HttpStatusCode.OK, HttpStatusCode.NotFound], results.OrderBy(code => code));
                Assert.Equal(MemberRole.Manager, await RoleOfAsync(hotel, user));
            }
        }

        [Fact]
        public async Task BeingInOtherPeoplesTeams_DoesNotUseUpTheLimitOfOwnHotels()
        {
            var user = await Data.AddUserAsync();
            var client = Fixture.CreateClientFor(user);
            for (var i = 0; i < HotelLimits.PendingPerOwnerMax; i++)
            {
                var hotel = await Data.AddHotelAsync();
                await Data.AddMemberAsync(hotel, user);
                await Fixture.WithDbAsync(context => context.Hotels
                    .Where(h => h.Id == hotel)
                    .ExecuteUpdateAsync(set => set.SetProperty(h => h.Status, HotelStatus.PendingReview), Ct));
            }

            var statuses = new List<HttpStatusCode>();
            for (var i = 0; i <= HotelLimits.PendingPerOwnerMax; i++)
            {
                var response = await client.PostAsJsonAsync(
                    "/api/hotels", new { name = $"Mine {i}", address = "Main street 1", city = "Lviv" }, Ct);
                statuses.Add(response.StatusCode);
            }

            Assert.All(statuses.SkipLast(1), status => Assert.Equal(HttpStatusCode.Created, status));
            Assert.Equal(HttpStatusCode.Conflict, statuses[^1]);
            var mine = await client.GetFromJsonAsync<List<HotelDto>>("/api/hotels/my?pageSize=100", Ct);
            Assert.Equal(2 * HotelLimits.PendingPerOwnerMax, mine!.Count);
        }
    }
}
