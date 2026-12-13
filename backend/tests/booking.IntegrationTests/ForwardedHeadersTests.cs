using System.Net;
using System.Net.Http.Json;
using booking.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace booking.IntegrationTests
{
    // Limits counted by address must see the client's address, and must not take anyone's word for it.
    public class ForwardedHeadersTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private const string Peer = "X-Test-Peer";
        private const string WebServer = "10.0.0.5";

        private HttpClient ClientTrusting(string? proxy)
        {
            var settings = new Dictionary<string, string?> { ["RateLimiting:AuthPerMinute"] = "1" };
            if (proxy != null)
            {
                settings["ForwardedHeaders:KnownProxies:0"] = proxy;
            }

            return Fixture.CreateCustomClient(
                settings, services => services.AddSingleton<IStartupFilter, PeerAddressFilter>());
        }

        private static async Task<HttpStatusCode> LoginAsync(HttpClient client, string peer, string forwardedFor)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
            {
                Content = JsonContent.Create(new { email = "nobody@example.test", password = "whatever-pass" })
            };
            request.Headers.Add(Peer, peer);
            request.Headers.Add("X-Forwarded-For", forwardedFor);
            return (await client.SendAsync(request, Ct)).StatusCode;
        }

        [Fact]
        public async Task FromAKnownProxy_EachClientHasItsOwnLimit()
        {
            var client = ClientTrusting(WebServer);

            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, WebServer, "203.0.113.1"));
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, WebServer, "203.0.113.2"));
            Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, WebServer, "203.0.113.1"));
        }

        [Fact]
        public async Task OnlyTheEntryAddedByTheProxy_Counts()
        {
            var client = ClientTrusting(WebServer);

            // Whatever stands to the left was written by the client, and changing it buys nothing.
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, WebServer, "6.6.6.6, 203.0.113.1"));
            Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, WebServer, "7.7.7.7, 203.0.113.1"));
        }

        [Fact]
        public async Task ProxyConnectingOverIpv6MappedIpv4_IsStillKnown()
        {
            var client = ClientTrusting(WebServer);
            var mapped = $"::ffff:{WebServer}";

            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, mapped, "203.0.113.1"));
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, mapped, "203.0.113.2"));
        }

        [Theory]
        [InlineData(WebServer)]
        [InlineData(null)]
        public async Task FromAnyoneElse_TheHeaderIsIgnored(string? configured)
        {
            var client = ClientTrusting(configured);

            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, "198.51.100.7", "203.0.113.1"));
            Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, "198.51.100.7", "203.0.113.2"));
        }

        [Fact]
        public void UnreadableProxyAddress_StopsTheApplicationAtStartup()
        {
            Assert.ThrowsAny<Exception>(() => ClientTrusting("web-server"));
        }

        // The test server has no network connection, so this plays the part of the peer's address.
        private sealed class PeerAddressFilter : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
            {
                app.Use((context, following) =>
                {
                    context.Connection.RemoteIpAddress = IPAddress.Parse(context.Request.Headers[Peer].ToString());
                    return following(context);
                });
                next(app);
            };
        }
    }
}
