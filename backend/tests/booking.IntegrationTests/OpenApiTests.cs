using System.Net;
using System.Text.Json;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    public class OpenApiTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        [Fact]
        public async Task OpenApiDocument_DeclaresTheBearerSchemeAndDocumentsTheEndpoints()
        {
            var response = await Fixture.CreateDevelopmentClient().GetAsync("/openapi/v1.json", Ct);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
            var root = document.RootElement;

            var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
            Assert.Equal("http", bearer.GetProperty("type").GetString());
            Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
            Assert.Equal("JWT", bearer.GetProperty("bearerFormat").GetString());
            Assert.Contains(root.GetProperty("security").EnumerateArray(), r => r.TryGetProperty("Bearer", out _));

            var paths = root.GetProperty("paths").EnumerateObject().Select(p => p.Name.ToLowerInvariant()).ToList();
            Assert.Contains("/api/search/room-types", paths);
            Assert.Contains("/api/auth/register", paths);
            Assert.Contains("/api/bookings/my", paths);
        }

        [Fact]
        public async Task OpenApiDocument_IsNotExposedOutsideDevelopment()
        {
            var response = await Fixture.CreateAnonymousClient().GetAsync("/openapi/v1.json", Ct);

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }
}
