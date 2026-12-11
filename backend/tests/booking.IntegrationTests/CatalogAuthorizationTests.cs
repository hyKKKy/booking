using System.Net;
using System.Net.Http.Json;
using System.Text;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    // Authorization matrix of the catalog and auth endpoints.
    // Reading hotels and room types is public; everything that changes them, and all rooms, is admin only.
    public class CatalogAuthorizationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        public enum Caller
        {
            Anonymous,
            RegularUser,
            Admin
        }

        private const HttpStatusCode Ok = HttpStatusCode.OK;
        private const HttpStatusCode Created = HttpStatusCode.Created;
        private const HttpStatusCode NoContent = HttpStatusCode.NoContent;
        private const HttpStatusCode Unauthorized = HttpStatusCode.Unauthorized;
        private const HttpStatusCode Forbidden = HttpStatusCode.Forbidden;

        // Placeholders in the path and body are replaced with ids of seeded data.
        private const string NewHotel = """{"name":"New Hotel","address":"Main street 2","city":"Kyiv"}""";
        private const string NewRoomType = """{"name":"Suite","capacity":2,"basePrice":150,"hotelId":"{hotelId}"}""";
        private const string UpdatedRoomType = """{"name":"Renamed","capacity":3,"basePrice":120}""";
        private const string NewRoom = """{"number":"N1","roomTypeId":"{roomTypeId}"}""";
        private const string UpdatedRoom = """{"number":"P1","roomTypeId":"{roomTypeId}"}""";

        private static (string Method, string Path, string? Body, HttpStatusCode Anonymous, HttpStatusCode User, HttpStatusCode Admin)[] Endpoints =>
        [
            ("GET", "/api/hotels", null, Ok, Ok, Ok),
            ("GET", "/api/hotels/{hotelId}", null, Ok, Ok, Ok),
            ("POST", "/api/hotels", NewHotel, Unauthorized, Forbidden, Created),
            ("PUT", "/api/hotels/{hotelId}", NewHotel, Unauthorized, Forbidden, NoContent),

            ("GET", "/api/roomtypes", null, Ok, Ok, Ok),
            ("GET", "/api/roomtypes/{roomTypeId}", null, Ok, Ok, Ok),
            ("POST", "/api/roomtypes", NewRoomType, Unauthorized, Forbidden, Created),
            ("PUT", "/api/roomtypes/{roomTypeId}", UpdatedRoomType, Unauthorized, Forbidden, NoContent),

            ("GET", "/api/rooms", null, Unauthorized, Forbidden, Ok),
            ("GET", "/api/rooms/{roomId}", null, Unauthorized, Forbidden, Ok),
            ("POST", "/api/rooms", NewRoom, Unauthorized, Forbidden, Created),
            ("PUT", "/api/rooms/{roomId}", UpdatedRoom, Unauthorized, Forbidden, NoContent),

            ("GET", "/api/auth/me", null, Unauthorized, Ok, Ok),
        ];

        public static TheoryData<string, string, string?, Caller, HttpStatusCode> Matrix
        {
            get
            {
                var data = new TheoryData<string, string, string?, Caller, HttpStatusCode>();
                foreach (var (method, path, body, anonymous, user, admin) in Endpoints)
                {
                    data.Add(method, path, body, Caller.Anonymous, anonymous);
                    data.Add(method, path, body, Caller.RegularUser, user);
                    data.Add(method, path, body, Caller.Admin, admin);
                }

                return data;
            }
        }

        [Theory]
        [MemberData(nameof(Matrix))]
        public async Task CatalogEndpoint_ByCaller_ReturnsExpectedStatus(
            string method, string path, string? body, Caller caller, HttpStatusCode expected)
        {
            var room = await Data.AddRoomTypeAsync();
            var user = await Data.AddUserAsync();
            var admin = await Data.AddAdminAsync();
            var client = caller switch
            {
                Caller.Anonymous => Fixture.CreateAnonymousClient(),
                Caller.RegularUser => Fixture.CreateClientFor(user),
                _ => Fixture.CreateClientFor(admin)
            };

            string Fill(string text) => text
                .Replace("{hotelId}", room.HotelId.ToString())
                .Replace("{roomTypeId}", room.Id.ToString())
                .Replace("{roomId}", room.RoomIds[0].ToString());

            var request = new HttpRequestMessage(new HttpMethod(method), Fill(path));
            if (body != null)
            {
                request.Content = new StringContent(Fill(body), Encoding.UTF8, "application/json");
            }

            var response = await client.SendAsync(request, Ct);

            Assert.Equal(expected, response.StatusCode);
        }

        [Fact]
        public async Task Register_Anonymous_IsAllowedAndLoginReturnsToken()
        {
            var client = Fixture.CreateAnonymousClient();
            var credentials = new { name = "New Guest", email = "guest@example.test", password = "a-long-test-password" };

            var register = await client.PostAsJsonAsync("/api/auth/register", credentials, Ct);
            var login = await client.PostAsJsonAsync(
                "/api/auth/login", new { credentials.email, credentials.password }, Ct);

            Assert.Equal(HttpStatusCode.OK, register.StatusCode);
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        [Fact]
        public async Task Login_WrongPassword_ReturnsUnauthorized()
        {
            var client = Fixture.CreateAnonymousClient();
            var register = await client.PostAsJsonAsync(
                "/api/auth/register", new { name = "Guest", email = "wrong@example.test", password = "right-password" }, Ct);
            Assert.Equal(HttpStatusCode.OK, register.StatusCode);

            var response = await client.PostAsJsonAsync(
                "/api/auth/login", new { email = "wrong@example.test", password = "other-password" }, Ct);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task AdminToken_AfterRoleIsLostInDatabase_StillWorksUntilItExpires()
        {
            // Documents current behaviour (roles live in the token); refresh tokens are on the roadmap.
            var admin = await Data.AddAdminAsync();
            var client = Fixture.CreateClientFor(admin);
            await Fixture.WithDbAsync(async context =>
            {
                var stored = await context.Users.FindAsync([admin.Id], Ct);
                stored!.Role = Entities.Enums.Role.RegularUser;
                await context.SaveChangesAsync(Ct);
            });

            var response = await client.GetAsync("/api/rooms", Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
