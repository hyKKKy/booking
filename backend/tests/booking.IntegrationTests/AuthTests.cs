using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using booking.DTOs.Auth;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace booking.IntegrationTests
{
    public class AuthTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private const string GoodPassword = "correct-horse";

        private Task<HttpResponseMessage> RegisterAsync(
            string email = "guest@example.test", string name = "Test Guest", string password = GoodPassword) =>
            Fixture.CreateAnonymousClient().PostAsJsonAsync("/api/auth/register", new { name, email, password }, Ct);

        private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
            Fixture.CreateAnonymousClient().PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);

        [Fact]
        public async Task Register_ValidInput_ReturnsCreatedUserWithoutSecrets()
        {
            var response = await RegisterAsync();

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            Assert.EndsWith("/api/Auth/me", response.Headers.Location!.AbsolutePath, StringComparison.OrdinalIgnoreCase);
            var json = await response.Content.ReadAsStringAsync(Ct);
            Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
            var user = System.Text.Json.JsonSerializer.Deserialize<UserDto>(
                json, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
            Assert.Equal("Test Guest", user!.Name);
            Assert.Equal("guest@example.test", user.Email);
            Assert.Equal(Role.RegularUser, user.Role);
        }

        [Fact]
        public async Task Register_ClientSendsRole_ItIsIgnored()
        {
            var response = await Fixture.CreateAnonymousClient().PostAsJsonAsync(
                "/api/auth/register",
                new { name = "Sneaky", email = "sneaky@example.test", password = GoodPassword, role = "Admin", id = Guid.NewGuid() },
                Ct);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            var role = await Fixture.WithDbAsync(context =>
                context.Users.Where(u => u.Email == "sneaky@example.test").Select(u => u.Role).SingleAsync(Ct));
            Assert.Equal(Role.RegularUser, role);
        }

        [Theory]
        [InlineData("password123")]
        [InlineData("QwertyUiop")]
        public async Task Register_CommonPassword_ReturnsBadRequestAndCreatesNothing(string password)
        {
            var response = await RegisterAsync(password: password);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadAsStringAsync(Ct);
            Assert.Contains("too common", body);
            Assert.DoesNotContain(password, body);
            Assert.False(await Fixture.WithDbAsync(context => context.Users.AnyAsync(Ct)));
        }

        [Fact]
        public async Task Login_ExistingAccountWithCommonPassword_StillSignsIn()
        {
            // The rule is for new passwords: it must not lock out people who registered before it.
            var user = await Data.AddUserAsync();
            var hash = BCrypt.Net.BCrypt.HashPassword("password123");
            await Fixture.WithDbAsync(context => context.Users
                .Where(u => u.Id == user.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.PasswordHash, hash), Ct));

            var response = await LoginAsync(user.Email!, "password123");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Register_PasswordIsStoredAsHashOnly()
        {
            await RegisterAsync();

            var stored = await Fixture.WithDbAsync(context => context.Users.Select(u => u.PasswordHash).SingleAsync(Ct));

            Assert.NotEqual(GoodPassword, stored);
            Assert.StartsWith("$2", stored);
        }

        [Fact]
        public async Task Register_EmailInMixedCase_IsStoredInLowerCase()
        {
            await RegisterAsync(email: "Mixed.Case@Example.TEST");

            var stored = await Fixture.WithDbAsync(context => context.Users.Select(u => u.Email).SingleAsync(Ct));

            Assert.Equal("mixed.case@example.test", stored);
        }

        [Theory]
        [InlineData("guest@example.test")]
        [InlineData("GUEST@Example.Test")]
        public async Task Register_EmailAlreadyUsed_ReturnsConflict(string secondEmail)
        {
            await RegisterAsync();

            var response = await RegisterAsync(email: secondEmail);

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Equal(1, await Fixture.WithDbAsync(context => context.Users.CountAsync(Ct)));
        }

        [Fact]
        public async Task Register_SameEmailInParallel_ExactlyOneSucceeds()
        {
            // The check and the insert are not atomic; the unique index (SQLSTATE 23505) decides.
            var responses = await RunInParallelAsync(
                Enumerable.Range(0, 6).Select<int, Func<Task<HttpResponseMessage>>>(_ => () => RegisterAsync()));

            Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
            Assert.All(
                responses.Where(r => r.StatusCode != HttpStatusCode.Created),
                r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        }

        public static TheoryData<string, string, string, string> InvalidRegistrations => new()
        {
            { "name too short", "A", "guest@example.test", GoodPassword },
            { "name too long", new string('a', 101), "guest@example.test", GoodPassword },
            { "email without at", "Guest", "guest.example.test", GoodPassword },
            { "email empty", "Guest", "", GoodPassword },
            { "email too long", "Guest", new string('a', 250) + "@example.test", GoodPassword },
            { "password too short", "Guest", "guest@example.test", "1234567" },
            { "password empty", "Guest", "guest@example.test", "" },
            { "password of four emoji", "Guest", "guest@example.test", "\U0001F600\U0001F600\U0001F600\U0001F600" },
            { "password over 72 bytes", "Guest", "guest@example.test", new string('a', 73) },
            { "password over 72 bytes in two-byte letters", "Guest", "guest@example.test", new string('é', 37) },
        };

        [Theory]
        [MemberData(nameof(InvalidRegistrations))]
        public async Task Register_InvalidInput_ReturnsBadRequestAndCreatesNothing(
            string reason, string name, string email, string password)
        {
            var response = await RegisterAsync(email, name, password);

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{reason}: got {response.StatusCode}");
            Assert.Equal(0, await Fixture.WithDbAsync(context => context.Users.CountAsync(Ct)));
        }

        [Theory]
        [InlineData(8)]
        [InlineData(72)]
        public async Task Register_PasswordAtTheLimits_IsAccepted(int length)
        {
            // Exactly this long, and not on the list of common passwords ("aaaaaaaa" is).
            var password = string.Concat(Enumerable.Repeat("vK7#", 18))[..length];

            var response = await RegisterAsync(password: password);

            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        }

        [Fact]
        public async Task Register_PasswordWithSpacesAtTheEnds_IsKeptExactly()
        {
            await RegisterAsync(password: "  spaced out  ");

            var exact = await LoginAsync("guest@example.test", "  spaced out  ");
            var trimmed = await LoginAsync("guest@example.test", "spaced out");

            Assert.Equal(HttpStatusCode.OK, exact.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, trimmed.StatusCode);
        }

        [Fact]
        public async Task Register_MissingFields_ReturnsBadRequest()
        {
            var response = await Fixture.CreateAnonymousClient().PostAsJsonAsync(
                "/api/auth/register", new { email = "guest@example.test" }, Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Login_CorrectCredentials_ReturnsTokenThatOpensMe()
        {
            await RegisterAsync();

            var login = await LoginAsync("guest@example.test", GoodPassword);
            var token = (await login.Content.ReadFromJsonAsync<TokenDto>(Ct))!.AccessToken;
            var client = Fixture.CreateAnonymousClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var me = await client.GetAsync("/api/auth/me", Ct);

            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            Assert.Equal(HttpStatusCode.OK, me.StatusCode);
            var profile = await me.Content.ReadFromJsonAsync<UserDto>(Ct);
            Assert.Equal("guest@example.test", profile!.Email);
            Assert.Equal(Role.RegularUser, profile.Role);
        }

        [Fact]
        public async Task Login_EmailInOtherCase_Works()
        {
            await RegisterAsync();

            var response = await LoginAsync("GUEST@EXAMPLE.TEST", GoodPassword);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task Login_WrongPasswordAndUnknownEmail_GiveTheSameAnswer()
        {
            await RegisterAsync();

            var wrongPassword = await LoginAsync("guest@example.test", "some-other-password");
            var unknownEmail = await LoginAsync("nobody@example.test", "some-other-password");

            Assert.Equal(HttpStatusCode.Unauthorized, wrongPassword.StatusCode);
            Assert.Equal(HttpStatusCode.Unauthorized, unknownEmail.StatusCode);
            Assert.Equal(
                await wrongPassword.Content.ReadAsStringAsync(Ct),
                await unknownEmail.Content.ReadAsStringAsync(Ct));
        }

        [Theory]
        [InlineData("", "x")]
        [InlineData("guest@example.test", "")]
        public async Task Login_MissingValues_ReturnsBadRequest(string email, string password)
        {
            var response = await LoginAsync(email, password);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Login_HugePassword_IsRejectedBeforeHashing()
        {
            var response = await LoginAsync("guest@example.test", new string('a', 129));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Me_AdminUser_ReportsTheAdminRole()
        {
            var admin = await Data.AddAdminAsync();

            var me = await Fixture.CreateClientFor(admin).GetFromJsonAsync<UserDto>("/api/auth/me", Ct);

            Assert.Equal(Role.Admin, me!.Role);
            Assert.Equal(admin.Email, me.Email);
        }
    }
}
