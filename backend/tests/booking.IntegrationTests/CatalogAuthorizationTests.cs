using System.Net;
using System.Net.Http.Json;
using System.Text;
using booking.IntegrationTests.Infrastructure;
using booking.Entities.Enums;

namespace booking.IntegrationTests
{
    // Authorization matrix of the catalog and auth endpoints.
    // Reading hotels and room types is public. Changing them, and everything about rooms, is for the hotel's
    // members and admins; to anyone else the hotel's things do not exist.
    public class CatalogAuthorizationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        public enum Caller
        {
            Anonymous,
            RegularUser,
            Owner,
            Manager,
            Admin
        }

        private const HttpStatusCode Ok = HttpStatusCode.OK;
        private const HttpStatusCode Created = HttpStatusCode.Created;
        private const HttpStatusCode NoContent = HttpStatusCode.NoContent;
        private const HttpStatusCode Unauthorized = HttpStatusCode.Unauthorized;
        private const HttpStatusCode NotFound = HttpStatusCode.NotFound;

        // Placeholders in the path and body are replaced with ids of seeded data.
        private const string NewHotel = """{"name":"New Hotel","address":"Main street 2","city":"Kyiv"}""";
        private const string NewRoomType = """{"name":"Suite","capacity":2,"basePrice":150,"hotelId":"{hotelId}"}""";
        private const string UpdatedRoomType = """{"name":"Renamed","capacity":3,"basePrice":120}""";
        private const string NewRoom = """{"number":"N1","roomTypeId":"{roomTypeId}"}""";
        private const string UpdatedRoom = """{"number":"P1","roomTypeId":"{roomTypeId}"}""";

        // Member is the status for the hotel's owner and for its manager alike.
        private static (string Method, string Path, string? Body, HttpStatusCode Anonymous, HttpStatusCode User, HttpStatusCode Member, HttpStatusCode Admin)[] Endpoints =>
        [
            ("GET", "/api/hotels", null, Ok, Ok, Ok, Ok),
            ("GET", "/api/hotels/{hotelId}", null, Ok, Ok, Ok, Ok),
            ("GET", "/api/hotels/my", null, Unauthorized, Ok, Ok, Ok),
            ("POST", "/api/hotels", NewHotel, Unauthorized, Created, Created, Created),
            ("PUT", "/api/hotels/{hotelId}", NewHotel, Unauthorized, NotFound, NoContent, NoContent),

            ("GET", "/api/roomtypes", null, Ok, Ok, Ok, Ok),
            ("GET", "/api/roomtypes/{roomTypeId}", null, Ok, Ok, Ok, Ok),
            ("POST", "/api/roomtypes", NewRoomType, Unauthorized, NotFound, Created, Created),
            ("PUT", "/api/roomtypes/{roomTypeId}", UpdatedRoomType, Unauthorized, NotFound, NoContent, NoContent),

            ("GET", "/api/rooms", null, Unauthorized, Ok, Ok, Ok),
            ("GET", "/api/rooms/{roomId}", null, Unauthorized, NotFound, Ok, Ok),
            ("POST", "/api/rooms", NewRoom, Unauthorized, NotFound, Created, Created),
            ("PUT", "/api/rooms/{roomId}", UpdatedRoom, Unauthorized, NotFound, NoContent, NoContent),

            ("GET", "/api/auth/me", null, Unauthorized, Ok, Ok, Ok),
        ];

        public static TheoryData<string, string, string?, Caller, HttpStatusCode> Matrix
        {
            get
            {
                var data = new TheoryData<string, string, string?, Caller, HttpStatusCode>();
                foreach (var (method, path, body, anonymous, user, member, admin) in Endpoints)
                {
                    data.Add(method, path, body, Caller.Anonymous, anonymous);
                    data.Add(method, path, body, Caller.RegularUser, user);
                    data.Add(method, path, body, Caller.Owner, member);
                    data.Add(method, path, body, Caller.Manager, member);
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
            if (caller is Caller.Owner or Caller.Manager)
            {
                await Data.AddMemberAsync(
                    room.HotelId, user, caller == Caller.Owner ? MemberRole.Owner : MemberRole.Manager);
            }

            var client = caller switch
            {
                Caller.Anonymous => Fixture.CreateAnonymousClient(),
                Caller.Admin => Fixture.CreateClientFor(admin),
                _ => Fixture.CreateClientFor(user)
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

            var response = await client.PostAsync($"/api/hotels/{await Data.AddHotelAsync()}/suspend", null, Ct);

            Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        }
    }
}
