using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using booking.DTOs.Auth;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace booking.IntegrationTests
{
    // Refresh token rotation, reuse detection, logout and account lockout.
    public class SessionTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private const string Email = "guest@example.test";
        private const string Password = "correct-horse";

        private HttpClient Client => Fixture.CreateAnonymousClient();

        private Task RegisterAsync() =>
            Client.PostAsJsonAsync("/api/auth/register", new { name = "Guest", email = Email, password = Password }, Ct);

        private Task<HttpResponseMessage> LoginAsync(string password = Password) =>
            Client.PostAsJsonAsync("/api/auth/login", new { email = Email, password }, Ct);

        private async Task<TokenDto> SignInAsync()
        {
            var response = await LoginAsync();
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<TokenDto>(Ct))!;
        }

        private Task<HttpResponseMessage> RefreshAsync(string refreshToken) =>
            Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken }, Ct);

        private Task<HttpResponseMessage> LogoutAsync(string refreshToken) =>
            Client.PostAsJsonAsync("/api/auth/logout", new { refreshToken }, Ct);

        private async Task<HttpStatusCode> MeAsync(string accessToken)
        {
            var client = Client;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            return (await client.GetAsync("/api/auth/me", Ct)).StatusCode;
        }

        [Fact]
        public async Task APasswordChangedWhileSigningIn_LeavesNoNewSession()
        {
            await RegisterAsync();
            // The user as the sign-in read it, before a reset renewed the stamp in the database.
            var checkedUser = await Fixture.WithDbAsync(c => c.Users.AsNoTracking().SingleAsync(u => u.Email == Email, Ct));
            await Fixture.WithDbAsync(c => c.Users.ExecuteUpdateAsync(
                set => set.SetProperty(u => u.SecurityStamp, Guid.NewGuid().ToString()), Ct));
            using var scope = Fixture.Services.CreateScope();

            var token = await scope.ServiceProvider.GetRequiredService<IRefreshTokenService>().IssueAsync(checkedUser, Ct);

            Assert.Null(token);
            Assert.False(await Fixture.WithDbAsync(c => c.RefreshTokens.AnyAsync(Ct)));
        }

        [Fact]
        public async Task Login_ReturnsAShortLivedAccessTokenAndARefreshToken()
        {
            await RegisterAsync();

            var tokens = await SignInAsync();

            Assert.Equal("Bearer", tokens.TokenType);
            Assert.Equal(900, tokens.ExpiresIn);
            var lifetime = new JwtSecurityTokenHandler().ReadJwtToken(tokens.AccessToken).ValidTo - DateTime.UtcNow;
            Assert.InRange(lifetime, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
            Assert.Equal(HttpStatusCode.OK, await MeAsync(tokens.AccessToken));
        }

        [Fact]
        public async Task RefreshTokens_AreStoredOnlyAsHashes()
        {
            await RegisterAsync();
            var tokens = await SignInAsync();

            var stored = await Fixture.WithDbAsync(context => context.RefreshTokens.Select(t => t.TokenHash).SingleAsync(Ct));

            Assert.NotEqual(tokens.RefreshToken, stored);
            Assert.Equal(64, stored.Length);
        }

        [Fact]
        public async Task Refresh_ValidToken_ReturnsNewTokensThatWork()
        {
            await RegisterAsync();
            var first = await SignInAsync();

            var response = await RefreshAsync(first.RefreshToken);
            var second = await response.Content.ReadFromJsonAsync<TokenDto>(Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.NotEqual(first.RefreshToken, second!.RefreshToken);
            Assert.Equal(HttpStatusCode.OK, await MeAsync(second.AccessToken));
            Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(second.RefreshToken)).StatusCode);
        }

        [Fact]
        public async Task Refresh_ReusedToken_EndsThatLoginButNotOtherLogins()
        {
            await RegisterAsync();
            var stolen = await SignInAsync();
            var otherDevice = await SignInAsync();
            var rotated = await (await RefreshAsync(stolen.RefreshToken)).Content.ReadFromJsonAsync<TokenDto>(Ct);

            var reuse = await RefreshAsync(stolen.RefreshToken);
            var afterReuse = await RefreshAsync(rotated!.RefreshToken);
            var other = await RefreshAsync(otherDevice.RefreshToken);

            Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, afterReuse.StatusCode);
            Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        }

        [Fact]
        public async Task Refresh_SameTokenInParallel_AtMostOneSucceedsAndTheLoginEnds()
        {
            await RegisterAsync();
            var tokens = await SignInAsync();

            var responses = await RunInParallelAsync(
                Enumerable.Range(0, 6).Select<int, Func<Task<HttpResponseMessage>>>(_ => () => RefreshAsync(tokens.RefreshToken)));

            var winner = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
            Assert.All(responses.Where(r => r != winner), r => Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode));
            // The other five presented a used token, so the family is revoked, including the winner's new token.
            var issued = await winner.Content.ReadFromJsonAsync<TokenDto>(Ct);
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(issued!.RefreshToken)).StatusCode);
        }

        [Fact]
        public async Task Refresh_JustBeforeExpiry_Works_AndAfterExpiry_DoesNot()
        {
            await RegisterAsync();
            var early = await SignInAsync();
            var late = await SignInAsync();

            Fixture.Time.Advance(TimeSpan.FromDays(14) - TimeSpan.FromMinutes(1));
            var beforeExpiry = await RefreshAsync(early.RefreshToken);
            Fixture.Time.Advance(TimeSpan.FromMinutes(2));
            var afterExpiry = await RefreshAsync(late.RefreshToken);

            Assert.Equal(HttpStatusCode.OK, beforeExpiry.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, afterExpiry.StatusCode);
        }

        [Fact]
        public async Task Refresh_CannotExtendASessionBeyondThirtyDays()
        {
            await RegisterAsync();
            var tokens = await SignInAsync();

            for (var i = 0; i < 2; i++)
            {
                Fixture.Time.Advance(TimeSpan.FromDays(13));
                var response = await RefreshAsync(tokens.RefreshToken);
                Assert.Equal(HttpStatusCode.OK, response.StatusCode);
                tokens = (await response.Content.ReadFromJsonAsync<TokenDto>(Ct))!;
            }
            Fixture.Time.Advance(TimeSpan.FromDays(5)); // day 31, although the last token was issued 5 days ago

            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(tokens.RefreshToken)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await LoginAsync()).StatusCode);
        }

        [Fact]
        public async Task Login_UserWithAnUnreadablePasswordHash_GetsUnauthorized()
        {
            var user = await Data.AddUserAsync();

            var response = await Client.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = Password }, Ct);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Refresh_UnknownToken_ReturnsUnauthorized()
        {
            var response = await RefreshAsync("not-a-token");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData("")]
        [InlineData(null)]
        public async Task Refresh_MissingToken_ReturnsBadRequest(string? token)
        {
            var response = await Client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = token }, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Logout_EndsThatLoginOnly_AndNeedsNoAccessToken()
        {
            await RegisterAsync();
            var here = await SignInAsync();
            var there = await SignInAsync();

            var response = await LogoutAsync(here.RefreshToken);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(here.RefreshToken)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(there.RefreshToken)).StatusCode);
        }

        [Fact]
        public async Task Logout_UnknownToken_IsNoContent()
        {
            Assert.Equal(HttpStatusCode.NoContent, (await LogoutAsync("not-a-token")).StatusCode);
        }

        [Fact]
        public async Task LogoutAll_EndsEveryLoginOfTheUser()
        {
            await RegisterAsync();
            var here = await SignInAsync();
            var there = await SignInAsync();
            var client = Client;
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", here.AccessToken);

            var response = await client.PostAsync("/api/auth/logout-all", null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(here.RefreshToken)).StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(there.RefreshToken)).StatusCode);
        }

        [Fact]
        public async Task LogoutAll_Anonymous_ReturnsUnauthorized()
        {
            var response = await Client.PostAsync("/api/auth/logout-all", null, Ct);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Login_FiveWrongPasswords_LocksTheAccountForFifteenMinutes()
        {
            await RegisterAsync();
            for (var i = 0; i < 5; i++)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync("wrong-password")).StatusCode);
            }

            var whileLocked = await LoginAsync();
            Fixture.Time.Advance(TimeSpan.FromMinutes(14));
            var stillLocked = await LoginAsync();
            Fixture.Time.Advance(TimeSpan.FromMinutes(2));
            var afterwards = await LoginAsync();

            Assert.Equal(HttpStatusCode.Unauthorized, whileLocked.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, stillLocked.StatusCode);
            Assert.Equal(HttpStatusCode.OK, afterwards.StatusCode);
        }

        [Fact]
        public async Task Login_CorrectPasswordBeforeTheLimit_ResetsTheCount()
        {
            await RegisterAsync();
            for (var round = 0; round < 3; round++)
            {
                for (var i = 0; i < 4; i++)
                {
                    await LoginAsync("wrong-password");
                }

                Assert.Equal(HttpStatusCode.OK, (await LoginAsync()).StatusCode);
            }
        }

        [Fact]
        public async Task Login_AfterTheLockoutEnds_CountsFromZeroAgain()
        {
            await RegisterAsync();
            for (var i = 0; i < 5; i++)
            {
                await LoginAsync("wrong-password");
            }
            Fixture.Time.Advance(TimeSpan.FromMinutes(16));

            await LoginAsync("wrong-password");
            var response = await LoginAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Login_ManyWrongPasswordsInParallel_LockTheAccountAfterFiveChecks()
        {
            await RegisterAsync();

            await RunInParallelAsync(
                Enumerable.Range(0, 20).Select<int, Func<Task<HttpResponseMessage>>>(_ => () => LoginAsync("wrong-password")));

            var user = await Fixture.WithDbAsync(context => context.Users.SingleAsync(Ct));
            Assert.Equal(5, user.AccessFailedCount);
            Assert.NotNull(user.LockoutEnd);
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync()).StatusCode);
        }
    }
}
