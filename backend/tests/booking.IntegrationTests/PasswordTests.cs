using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using booking.DTOs.Auth;
using booking.Entities;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace booking.IntegrationTests
{
    // Password reset by email link and password change for a signed-in user.
    public class PasswordTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private const string Email = "guest@example.test";
        private const string Password = "correct-horse";
        private const string NewPassword = "battery-staple-9";

        private HttpClient Client => Fixture.CreateAnonymousClient();

        private static string TokenIn(OutgoingEmail email) => Regex.Match(email.Body, "#token=([0-9A-F]+)").Groups[1].Value;

        private Task RegisterAsync() =>
            Client.PostAsJsonAsync("/api/auth/register", new { name = "Guest", email = Email, password = Password }, Ct);

        private Task<HttpResponseMessage> ForgotAsync(string email) =>
            Client.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct);

        private Task<HttpResponseMessage> ResetAsync(string token, string password = NewPassword) =>
            Client.PostAsJsonAsync("/api/auth/reset-password", new { token, newPassword = password }, Ct);

        private Task<HttpResponseMessage> LoginAsync(string password) =>
            Client.PostAsJsonAsync("/api/auth/login", new { email = Email, password }, Ct);

        private async Task<OutgoingEmail?> SendDueAndTakeResetAsync()
        {
            using var scope = Fixture.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IEmailOutbox>().SendDueAsync(Ct);
            return Fixture.Emails.Sent.LastOrDefault(e => e.Subject.Contains("Reset"));
        }

        private Task<User> LoadUserAsync() =>
            Fixture.WithDbAsync(context => context.Users.AsNoTracking().SingleAsync(u => u.Email == Email, Ct));

        private async Task<TokenDto> SignInAsync(string password = Password)
        {
            var response = await LoginAsync(password);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<TokenDto>(Ct))!;
        }

        private HttpClient ClientWith(string accessToken)
        {
            var client = Client;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return client;
        }

        [Fact]
        public async Task Reset_SetsANewPasswordOnce_AndEndsEverySession()
        {
            await RegisterAsync();
            var session = await SignInAsync();

            var asked = await ForgotAsync("Guest@Example.test");
            var email = await SendDueAndTakeResetAsync();
            var token = TokenIn(email!);
            var first = await ResetAsync(token);
            var again = await ResetAsync(token, "another-password-1");

            Assert.Equal(HttpStatusCode.NoContent, asked.StatusCode);
            Assert.Equal(Email, email!.Recipient);
            Assert.Contains("https://web.example.test/reset-password#token=", email.Body);
            Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(Password)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(NewPassword)).StatusCode);
            var refreshed = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = session.RefreshToken }, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, refreshed.StatusCode);
        }

        [Fact]
        public async Task Forgot_AnswersTheSameForAnUnknownAddress_AndSendsNothing()
        {
            await RegisterAsync();
            var known = await ForgotAsync(Email);
            var unknown = await ForgotAsync("nobody@example.test");
            await SendDueAndTakeResetAsync();

            Assert.Equal(known.StatusCode, unknown.StatusCode);
            Assert.DoesNotContain(Fixture.Emails.Sent, e => e.Recipient == "nobody@example.test");
        }

        [Fact]
        public async Task Reset_ConfirmsTheAddress_AndEndsALockout()
        {
            await RegisterAsync();
            for (int i = 0; i < 5; i++)
            {
                await LoginAsync("wrong-password-" + i);
            }

            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(Password)).StatusCode);
            await ForgotAsync(Email);
            var token = TokenIn((await SendDueAndTakeResetAsync())!);

            await ResetAsync(token);
            var user = await LoadUserAsync();

            Assert.True(user.EmailConfirmed);
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(NewPassword)).StatusCode);
        }

        [Fact]
        public async Task Reset_RefusesAnExpiredLink_AndAWeakPassword()
        {
            await RegisterAsync();
            await ForgotAsync(Email);
            var token = TokenIn((await SendDueAndTakeResetAsync())!);

            var weak = await ResetAsync(token, "password");
            Fixture.Time.Advance(EmailLimits.PasswordResetLinkLifetime + TimeSpan.FromMinutes(1));
            var expired = await ResetAsync(token);

            Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(Password)).StatusCode);
        }

        [Fact]
        public async Task ANewRequest_ReplacesTheEarlierLink()
        {
            await RegisterAsync();
            await ForgotAsync(Email);
            var older = TokenIn((await SendDueAndTakeResetAsync())!);
            await ForgotAsync(Email);
            var newer = TokenIn((await SendDueAndTakeResetAsync())!);

            var withOlder = await ResetAsync(older);
            var withNewer = await ResetAsync(newer);

            Assert.NotEqual(older, newer);
            Assert.Equal(HttpStatusCode.BadRequest, withOlder.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, withNewer.StatusCode);
        }

        [Fact]
        public async Task Change_NeedsTheCurrentPassword_AndKeepsTheCallerSignedInOnANewSession()
        {
            await RegisterAsync();
            var old = await SignInAsync();
            var other = await SignInAsync();
            var client = ClientWith(old.AccessToken);

            var wrong = await client.PostAsJsonAsync(
                "/api/auth/change-password", new { currentPassword = "not-it-at-all", newPassword = NewPassword }, Ct);
            var changed = await client.PostAsJsonAsync(
                "/api/auth/change-password", new { currentPassword = Password, newPassword = NewPassword }, Ct);
            var fresh = await changed.Content.ReadFromJsonAsync<TokenDto>(Ct);

            Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
            Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(Password)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync(NewPassword)).StatusCode);
            var oldRefresh = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = old.RefreshToken }, Ct);
            var otherRefresh = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = other.RefreshToken }, Ct);
            var freshRefresh = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = fresh!.RefreshToken }, Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, oldRefresh.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, otherRefresh.StatusCode);
            Assert.Equal(HttpStatusCode.OK, freshRefresh.StatusCode);
        }

        [Fact]
        public async Task Change_RefusesTheSamePassword_AndAnonymousCallers()
        {
            await RegisterAsync();
            var session = await SignInAsync();

            var same = await ClientWith(session.AccessToken).PostAsJsonAsync(
                "/api/auth/change-password", new { currentPassword = Password, newPassword = Password }, Ct);
            var anonymous = await Client.PostAsJsonAsync(
                "/api/auth/change-password", new { currentPassword = Password, newPassword = NewPassword }, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }

        [Fact]
        public async Task Change_CountsWrongGuessesTowardsTheLockout()
        {
            await RegisterAsync();
            var session = await SignInAsync();
            var client = ClientWith(session.AccessToken);

            for (int i = 0; i < 5; i++)
            {
                await client.PostAsJsonAsync(
                    "/api/auth/change-password", new { currentPassword = "wrong-guess-" + i, newPassword = NewPassword }, Ct);
            }

            var right = await client.PostAsJsonAsync(
                "/api/auth/change-password", new { currentPassword = Password, newPassword = NewPassword }, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, right.StatusCode);
        }
    }
}
