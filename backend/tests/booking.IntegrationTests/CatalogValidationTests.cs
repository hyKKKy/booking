using System.Net;
using System.Net.Http.Json;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    // Boundary tests of the input limits. The numbers are written out on purpose: if someone changes
    // a limit, these tests must be changed on purpose too.
    public class CatalogValidationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private static string Text(int length) => new('a', length);

        private async Task<HttpClient> AdminClientAsync() => Fixture.CreateClientFor(await Data.AddAdminAsync());

        private static object Hotel(string? name = null, string? address = null, string? city = null, string? description = null) =>
            new
            {
                name = name ?? "Crown",
                address = address ?? "Main street 1",
                city = city ?? "Lviv",
                description
            };

        private static object RoomType(Guid hotelId, string? name = null, int capacity = 2, decimal price = 100m, string? description = null) =>
            new { name = name ?? "Double", capacity, basePrice = price, description, hotelId };

        [Theory]
        [InlineData("name", 2, 100)]
        [InlineData("address", 5, 200)]
        [InlineData("city", 2, 100)]
        public async Task CreateHotel_TextAtTheLimits_IsAcceptedAndOutsideIsRejected(string field, int min, int max)
        {
            var client = await AdminClientAsync();
            Task<HttpResponseMessage> Post(int length) => client.PostAsJsonAsync("/api/hotels", field switch
            {
                "name" => Hotel(name: Text(length)),
                "address" => Hotel(address: Text(length)),
                _ => Hotel(city: Text(length))
            }, Ct);

            Assert.Equal(HttpStatusCode.Created, (await Post(min)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await Post(max)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(min - 1)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(max + 1)).StatusCode);
        }

        [Fact]
        public async Task CreateHotel_DescriptionAtTheLimit_IsAcceptedAndOverIsRejected()
        {
            var client = await AdminClientAsync();

            var atLimit = await client.PostAsJsonAsync("/api/hotels", Hotel(description: Text(500)), Ct);
            var over = await client.PostAsJsonAsync("/api/hotels", Hotel(description: Text(501)), Ct);
            var none = await client.PostAsJsonAsync("/api/hotels", Hotel(description: null), Ct);

            Assert.Equal(HttpStatusCode.Created, atLimit.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, over.StatusCode);
            Assert.Equal(HttpStatusCode.Created, none.StatusCode);
        }

        [Fact]
        public async Task CreateHotel_SpacesAroundTheName_AreTrimmedBeforeValidation()
        {
            var client = await AdminClientAsync();

            var tooShort = await client.PostAsJsonAsync("/api/hotels", Hotel(name: "  a  "), Ct);

            Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        }

        [Fact]
        public async Task UpdateHotel_TextOverTheLimit_IsRejected()
        {
            var client = await AdminClientAsync();
            var hotelId = await Data.AddHotelAsync();

            var response = await client.PutAsJsonAsync($"/api/hotels/{hotelId}", Hotel(city: Text(101)), Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task CreateRoomType_NameAtTheLimits_IsAcceptedAndOutsideIsRejected()
        {
            var client = await AdminClientAsync();
            var hotelId = await Data.AddHotelAsync();
            Task<HttpResponseMessage> Post(int length) =>
                client.PostAsJsonAsync("/api/roomtypes", RoomType(hotelId, name: Text(length)), Ct);

            Assert.Equal(HttpStatusCode.Created, (await Post(2)).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await Post(50)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(1)).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post(51)).StatusCode);
        }

        [Theory]
        [InlineData(1, HttpStatusCode.Created)]
        [InlineData(10, HttpStatusCode.Created)]
        [InlineData(0, HttpStatusCode.BadRequest)]
        [InlineData(11, HttpStatusCode.BadRequest)]
        public async Task CreateRoomType_Capacity_IsLimitedToOneThroughTen(int capacity, HttpStatusCode expected)
        {
            var client = await AdminClientAsync();
            var hotelId = await Data.AddHotelAsync();

            var response = await client.PostAsJsonAsync("/api/roomtypes", RoomType(hotelId, capacity: capacity), Ct);

            Assert.Equal(expected, response.StatusCode);
        }

        [Theory]
        [InlineData(0.01, HttpStatusCode.Created)]
        [InlineData(100000, HttpStatusCode.Created)]
        [InlineData(0, HttpStatusCode.BadRequest)]
        [InlineData(0.009, HttpStatusCode.BadRequest)]
        [InlineData(100000.01, HttpStatusCode.BadRequest)]
        public async Task CreateRoomType_BasePrice_IsLimited(double price, HttpStatusCode expected)
        {
            var client = await AdminClientAsync();
            var hotelId = await Data.AddHotelAsync();

            var response = await client.PostAsJsonAsync("/api/roomtypes", RoomType(hotelId, price: (decimal)price), Ct);

            Assert.Equal(expected, response.StatusCode);
        }

        [Fact]
        public async Task CreateRoomType_DescriptionOverTheLimit_IsRejected()
        {
            var client = await AdminClientAsync();
            var hotelId = await Data.AddHotelAsync();

            var atLimit = await client.PostAsJsonAsync("/api/roomtypes", RoomType(hotelId, name: "A1", description: Text(200)), Ct);
            var over = await client.PostAsJsonAsync("/api/roomtypes", RoomType(hotelId, name: "A2", description: Text(201)), Ct);

            Assert.Equal(HttpStatusCode.Created, atLimit.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, over.StatusCode);
        }

        [Fact]
        public async Task CreateRoom_NumberAtTheLimit_IsAcceptedAndOverOrEmptyIsRejected()
        {
            var client = await AdminClientAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 0);
            Task<HttpResponseMessage> Post(string number) => client.PostAsJsonAsync(
                "/api/rooms", new { number, roomTypeId = room.Id }, Ct);

            Assert.Equal(HttpStatusCode.Created, (await Post("1")).StatusCode);
            Assert.Equal(HttpStatusCode.Created, (await Post("123456")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post("1234567")).StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, (await Post("")).StatusCode);
        }
    }
}
