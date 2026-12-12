using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Search;
using booking.IntegrationTests.Infrastructure;
using booking.Services.Search;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace booking.IntegrationTests
{
    public class RateLimitingTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private static Dictionary<string, string?> Limits(string name, int value) =>
            new() { [$"RateLimiting:{name}"] = value.ToString() };

        private static Task<HttpResponseMessage> Login(HttpClient client) =>
            client.PostAsJsonAsync("/api/auth/login", new { email = "nobody@example.test", password = "whatever-pass" });

        [Fact]
        public async Task Login_OverTheLimit_Returns429WithRetryAfterAndProblemDetails()
        {
            var client = Fixture.CreateCustomClient(Limits("AuthPerMinute", 3));

            for (var i = 0; i < 3; i++)
            {
                Assert.Equal(HttpStatusCode.Unauthorized, (await Login(client)).StatusCode);
            }
            var blocked = await Login(client);

            Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
            Assert.True(blocked.Headers.TryGetValues("Retry-After", out var retryAfter));
            Assert.InRange(int.Parse(retryAfter.Single()), 1, 60);
            Assert.Equal("application/problem+json", blocked.Content.Headers.ContentType?.MediaType);
            var problem = await blocked.Content.ReadFromJsonAsync<Dictionary<string, object>>(Ct);
            Assert.Equal("429", problem!["status"].ToString());
        }

        [Fact]
        public async Task Register_SharesTheAuthLimitWithLogin()
        {
            var client = Fixture.CreateCustomClient(Limits("AuthPerMinute", 2));

            await Login(client);
            await Login(client);
            var register = await client.PostAsJsonAsync(
                "/api/auth/register", new { name = "Guest", email = "guest@example.test", password = "correct-horse" }, Ct);

            Assert.Equal(HttpStatusCode.TooManyRequests, register.StatusCode);
            Assert.Equal(0, await Fixture.WithDbAsync(context => Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(context.Users, Ct)));
        }

        [Fact]
        public async Task Me_IsNotCountedInTheAuthLimit()
        {
            var user = await Data.AddUserAsync();
            var client = Fixture.CreateCustomClient(Limits("AuthPerMinute", 1), user: user);

            for (var i = 0; i < 5; i++)
            {
                Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me", Ct)).StatusCode);
            }
        }

        [Fact]
        public async Task Search_OverTheLimit_Returns429()
        {
            var client = Fixture.CreateCustomClient(Limits("SearchPerMinute", 2));
            var url = $"/api/search/room-types?city=Lviv&checkIn={Today.AddDays(5):yyyy-MM-dd}&checkOut={Today.AddDays(6):yyyy-MM-dd}&guests=2";

            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(url, Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync(url, Ct)).StatusCode);
        }

        [Fact]
        public async Task Bookings_AreLimitedPerUser_OtherUsersAreNotAffected()
        {
            var first = await Data.AddUserAsync();
            var second = await Data.AddUserAsync();
            var clients = Fixture.CreateCustomClients(Limits("BookingReadPerMinute", 2), first, second);
            var (firstClient, secondClient) = (clients[0], clients[1]);

            Assert.Equal(HttpStatusCode.OK, (await firstClient.GetAsync("/api/bookings/my", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await firstClient.GetAsync("/api/bookings/my", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await firstClient.GetAsync("/api/bookings/my", Ct)).StatusCode);

            Assert.Equal(HttpStatusCode.OK, (await secondClient.GetAsync("/api/bookings/my", Ct)).StatusCode);
        }

        [Fact]
        public async Task Bookings_ReadsDoNotUseUpTheWriteQuota()
        {
            var user = await Data.AddUserAsync();
            var settings = Limits("BookingReadPerMinute", 1);
            settings["RateLimiting:BookingWritePerMinute"] = "2";
            var client = Fixture.CreateCustomClients(settings, user)[0];

            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/bookings/my", Ct)).StatusCode);
            Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/bookings/my", Ct)).StatusCode);

            // Creating is still allowed (it fails validation here, but it is not rate limited).
            var create = await client.PostAsJsonAsync("/api/bookings", new { }, Ct);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, create.StatusCode);
        }

        [Fact]
        public async Task Bookings_CreatingOverTheWriteLimit_Returns429()
        {
            var user = await Data.AddUserAsync();
            var client = Fixture.CreateCustomClients(Limits("BookingWritePerMinute", 2), user)[0];

            await client.PostAsJsonAsync("/api/bookings", new { }, Ct);
            await client.PostAsJsonAsync("/api/bookings", new { }, Ct);
            var blocked = await client.PostAsJsonAsync("/api/bookings", new { }, Ct);

            Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        }

        [Theory]
        [InlineData("AuthPerMinute", "0")]
        [InlineData("SearchPerMinute", "-1")]
        [InlineData("BookingWritePerMinute", "0")]
        [InlineData("BookingReadPerMinute", "0")]
        public void InvalidLimit_StopsTheApplicationAtStartup(string name, string value)
        {
            var exception = Assert.ThrowsAny<Exception>(() =>
                Fixture.CreateCustomClient(new Dictionary<string, string?> { [$"RateLimiting:{name}"] = value }));

            Assert.Contains("RateLimitOptions", exception.ToString());
        }

        [Fact]
        public async Task UnhandledException_Returns500ProblemDetailsWithoutInternalDetails()
        {
            var client = Fixture.CreateCustomClient(configureServices: services =>
            {
                services.RemoveAll<ISearchService>();
                services.AddScoped<ISearchService, ThrowingSearchService>();
            });
            var url = $"/api/search/room-types?city=Lviv&checkIn={Today.AddDays(5):yyyy-MM-dd}&checkOut={Today.AddDays(6):yyyy-MM-dd}&guests=2";

            var response = await client.GetAsync(url, Ct);
            var body = await response.Content.ReadAsStringAsync(Ct);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            Assert.Contains("traceId", body);
            Assert.DoesNotContain("secret connection detail", body);
            Assert.DoesNotContain("ThrowingSearchService", body);
        }

        private sealed class ThrowingSearchService : ISearchService
        {
            public Task<booking.Common.Result<IReadOnlyList<RoomTypeSearchResultDto>>> SearchRoomTypesAsync(
                SearchRoomTypesQuery query, CancellationToken cancellationToken) =>
                throw new InvalidOperationException("secret connection detail");
        }
    }
}
