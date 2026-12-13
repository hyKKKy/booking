using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using booking.DTOs.Auth;
using booking.DTOs.Invitations;
using booking.Entities;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace booking.IntegrationTests
{
    public class EmailConfirmationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private const string Resend = "/api/auth/email-confirmation";
        private const string Confirm = "/api/auth/email-confirmation/confirm";

        private static string TokenIn(OutgoingEmail email) => Regex.Match(email.Body, "#token=([0-9A-F]+)").Groups[1].Value;

        private async Task<int> SendDueAsync()
        {
            using var scope = Fixture.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IEmailOutbox>().SendDueAsync(Ct);
        }

        private async Task<OutgoingEmail> SendAndTakeLastAsync()
        {
            await SendDueAsync();
            return Fixture.Emails.Sent[^1];
        }

        private Task<User> LoadUserAsync(string email) =>
            Fixture.WithDbAsync(context => context.Users.AsNoTracking().SingleAsync(u => u.Email == email, Ct));

        private Task<HttpResponseMessage> RegisterAsync(string email) =>
            Fixture.CreateAnonymousClient().PostAsJsonAsync(
                "/api/auth/register", new { name = "Guest", email, password = "correct-horse-battery" }, Ct);

        private static Task<HttpResponseMessage> ConfirmAsync(HttpClient client, string token) =>
            client.PostAsJsonAsync(Confirm, new { token }, Ct);

        private static Task<HttpResponseMessage> NewHotelAsync(HttpClient client) =>
            client.PostAsJsonAsync("/api/hotels", new { name = "Mine", address = "Main street 1", city = "Lviv" }, Ct);

        [Fact]
        public async Task Register_SendsALinkThatConfirmsTheSignedInAccountOnce()
        {
            var response = await RegisterAsync("Guest@Example.test");
            var email = await SendAndTakeLastAsync();
            var user = await LoadUserAsync("guest@example.test");
            var client = Fixture.CreateClientFor(user);

            var first = await ConfirmAsync(client, TokenIn(email));
            var again = await ConfirmAsync(client, TokenIn(email));
            var me = await client.GetFromJsonAsync<UserDto>("/api/auth/me", Ct);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.False(user.EmailConfirmed);
            Assert.Equal("guest@example.test", email.Recipient);
            Assert.Contains("https://web.example.test/confirm-email#token=", email.Body);
            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, again.StatusCode);
            Assert.True(me!.EmailConfirmed);
        }

        [Fact]
        public async Task TheLink_IsNoUseWithoutTheAccountItWasMadeFor()
        {
            await RegisterAsync("victim@example.test");
            var token = TokenIn(await SendAndTakeLastAsync());
            var other = await Data.AddUserAsync(confirmed: false);

            var anonymous = await ConfirmAsync(Fixture.CreateAnonymousClient(), token);
            var asOther = await ConfirmAsync(Fixture.CreateClientFor(other), token);

            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, asOther.StatusCode);
            Assert.False((await LoadUserAsync("victim@example.test")).EmailConfirmed);
            Assert.False((await LoadUserAsync(other.Email!)).EmailConfirmed);
        }

        [Fact]
        public async Task AnExpiredLink_DoesNotConfirm_AndANewOneReplacesIt()
        {
            await RegisterAsync("late@example.test");
            var old = TokenIn(await SendAndTakeLastAsync());
            var user = await LoadUserAsync("late@example.test");

            Fixture.Time.Advance(EmailLimits.ConfirmationLinkLifetime);
            var client = Fixture.CreateClientFor(user);
            var expired = await ConfirmAsync(client, old);
            var resent = await client.PostAsync(Resend, null, Ct);
            var fresh = TokenIn(await SendAndTakeLastAsync());
            var oldAgain = await ConfirmAsync(client, old);
            var confirmed = await ConfirmAsync(client, fresh);

            Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, resent.StatusCode);
            Assert.NotEqual(old, fresh);
            Assert.Equal(HttpStatusCode.BadRequest, oldAgain.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);
        }

        [Fact]
        public async Task AnAddress_GetsNoMoreThanItsDailyLimit_EvenAtTheSameMoment()
        {
            var user = await Data.AddUserAsync(confirmed: false);
            var client = Fixture.CreateClientFor(user);

            var statuses = await RunInParallelAsync(Enumerable.Range(0, EmailLimits.PerRecipientPerDay + 3)
                .Select<int, Func<Task<HttpStatusCode>>>(
                    _ => async () => (await client.PostAsync(Resend, null, Ct)).StatusCode));
            await SendDueAsync();

            Assert.Equal(EmailLimits.PerRecipientPerDay, statuses.Count(s => s == HttpStatusCode.NoContent));
            Assert.Equal(3, statuses.Count(s => s == HttpStatusCode.Conflict));
            Assert.Equal(EmailLimits.PerRecipientPerDay, Fixture.Emails.Sent.Count);
        }

        [Fact]
        public async Task ConfirmingWhileAskingForANewLink_DoesNotDeadlock()
        {
            for (var round = 0; round < 20; round++)
            {
                await RegisterAsync($"race{round}@example.test");
                var token = TokenIn(await SendAndTakeLastAsync());
                var client = Fixture.CreateClientFor(await LoadUserAsync($"race{round}@example.test"));

                var statuses = await RunInParallelAsync<HttpStatusCode>(
                [
                    async () => (await ConfirmAsync(client, token)).StatusCode,
                    async () => (await client.PostAsync(Resend, null, Ct)).StatusCode
                ]);

                Assert.DoesNotContain(HttpStatusCode.InternalServerError, statuses);
            }
        }

        [Theory]
        [InlineData("Call now <victim@example.test>")]
        [InlineData("<victim@example.test>")]
        [InlineData("a,victim@example.test")]
        public async Task OnlyABareAddress_IsAccepted(string email)
        {
            var owner = await Data.AddUserAsync();
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, owner);

            var registration = await RegisterAsync(email);
            var invitation = await Fixture.CreateClientFor(owner).PostAsJsonAsync(
                $"/api/hotels/{hotel}/invitations", new { email, role = "Manager" }, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, registration.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, invitation.StatusCode);
            Assert.Equal(0, await SendDueAsync());
        }

        [Fact]
        public void OutsideDevelopment_AnUnencryptedMailServerStopsTheStart()
        {
            var failure = Assert.ThrowsAny<Exception>(() => Fixture.CreateCustomClient(
                new Dictionary<string, string?> { ["Email:Security"] = "None" }));

            Assert.Contains("Email:Security", failure.ToString());
        }

        [Fact]
        public async Task AConfirmedAccount_IsSentNothing()
        {
            var user = await Data.AddUserAsync();

            var response = await Fixture.CreateClientFor(user).PostAsync(Resend, null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(0, await SendDueAsync());
        }

        [Fact]
        public async Task SendingByAUser_IsRateLimited()
        {
            var user = await Data.AddUserAsync(confirmed: false);
            var client = Fixture.CreateCustomClient(
                new Dictionary<string, string?> { ["RateLimiting:EmailPerMinute"] = "1" }, user: user);

            var first = await client.PostAsync(Resend, null, Ct);
            var second = await client.PostAsync(Resend, null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        }

        [Fact]
        public async Task AFailedSend_IsTriedAgainLater_AndTheLinkIsErasedOnceItIsSent()
        {
            await RegisterAsync("retry@example.test");
            Fixture.Emails.Down = true;
            var whileDown = await SendDueAsync();
            Fixture.Emails.Down = false;
            var tooSoon = await SendDueAsync();
            Fixture.Time.Advance(EmailLimits.RetryDelays[0]);
            var later = await SendDueAsync();
            var stored = await Fixture.WithDbAsync(context => context.EmailMessages.AsNoTracking().SingleAsync(Ct));

            Assert.Equal(0, whileDown);
            Assert.Equal(0, tooSoon);
            Assert.Equal(1, later);
            Assert.Equal(2, stored.Attempts);
            Assert.NotNull(stored.SentAt);
            Assert.Null(stored.Body);
        }

        [Fact]
        public async Task AMessageThatNeverGoesThrough_IsGivenUp()
        {
            await RegisterAsync("dead@example.test");
            Fixture.Emails.Down = true;
            for (var attempt = 0; attempt < EmailLimits.MaxAttempts; attempt++)
            {
                await SendDueAsync();
                Fixture.Time.Advance(EmailLimits.RetryDelays[^1]);
            }

            Fixture.Emails.Down = false;
            var afterwards = await SendDueAsync();
            var stored = await Fixture.WithDbAsync(context => context.EmailMessages.AsNoTracking().SingleAsync(Ct));

            Assert.Equal(0, afterwards);
            Assert.Equal(EmailLimits.MaxAttempts, stored.Attempts);
            Assert.NotNull(stored.FailedAt);
            Assert.Null(stored.Body);
        }

        [Fact]
        public async Task TwoSendersAtOnce_SendAMessageOnce()
        {
            await RegisterAsync("once@example.test");

            var sent = await RunInParallelAsync(Enumerable.Range(0, 4)
                .Select<int, Func<Task<int>>>(_ => SendDueAsync));

            Assert.Equal(1, sent.Sum());
            Assert.Single(Fixture.Emails.Sent);
        }

        [Fact]
        public async Task WithoutAConfirmedEmail_NoPropertyCanBeAdded_AndNobodyInvited()
        {
            var user = await Data.AddUserAsync(confirmed: false);
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, user);
            var client = Fixture.CreateClientFor(user);

            var property = await NewHotelAsync(client);
            var invitation = await client.PostAsJsonAsync(
                $"/api/hotels/{hotel}/invitations", new { email = "friend@example.test", role = "Manager" }, Ct);

            Assert.Equal(HttpStatusCode.Forbidden, property.StatusCode);
            Assert.Contains("email.not_confirmed", await property.Content.ReadAsStringAsync(Ct));
            Assert.Equal(HttpStatusCode.Forbidden, invitation.StatusCode);
            Assert.Equal(0, await SendDueAsync());
        }

        [Fact]
        public async Task AnInvitation_IsSentByEmail_AndAcceptedOnlyAfterConfirming()
        {
            var owner = await Data.AddUserAsync();
            var hotel = await Data.AddHotelAsync();
            await Data.AddMemberAsync(hotel, owner);

            var created = await (await Fixture.CreateClientFor(owner).PostAsJsonAsync(
                    $"/api/hotels/{hotel}/invitations", new { email = "new@example.test", role = "Manager" }, Ct))
                .Content.ReadFromJsonAsync<CreatedInvitationDto>(Ct);
            var invitationEmail = await SendAndTakeLastAsync();
            await RegisterAsync("new@example.test");
            var confirmationEmail = await SendAndTakeLastAsync();
            var client = Fixture.CreateClientFor(await LoadUserAsync("new@example.test"));
            var token = TokenIn(invitationEmail);

            var before = await client.PostAsJsonAsync("/api/invitations/accept", new { token }, Ct);
            await ConfirmAsync(client, TokenIn(confirmationEmail));
            var after = await client.PostAsJsonAsync("/api/invitations/accept", new { token }, Ct);

            Assert.True(created!.EmailSent);
            Assert.Equal(created.Token, token);
            Assert.Equal("new@example.test", invitationEmail.Recipient);
            Assert.Contains("\"Test Hotel\"", invitationEmail.Body);
            Assert.Equal(HttpStatusCode.Forbidden, before.StatusCode);
            Assert.Equal(HttpStatusCode.OK, after.StatusCode);
        }
    }
}
