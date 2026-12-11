using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Bookings;
using booking.DTOs.Hotels;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    public class PaginationTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task AddHotelsAsync(int count)
        {
            await Fixture.WithDbAsync(async context =>
            {
                for (var i = 0; i < count; i++)
                {
                    context.Hotels.Add(new booking.Entities.Hotel
                    {
                        Name = $"Hotel {i:000}",
                        Address = "Main street 1",
                        City = "Lviv"
                    });
                }
                await context.SaveChangesAsync(Ct);
            });
        }

        private static int Total(HttpResponseMessage response) =>
            int.Parse(response.Headers.GetValues("X-Total-Count").Single());

        [Fact]
        public async Task GetHotels_WithoutPaging_ReturnsFirstFiftyAndTheTotal()
        {
            await AddHotelsAsync(60);

            var response = await Fixture.CreateAnonymousClient().GetAsync("/api/hotels", Ct);
            var hotels = await response.Content.ReadFromJsonAsync<List<HotelDto>>(Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(50, hotels!.Count);
            Assert.Equal(60, Total(response));
            Assert.Equal("Hotel 000", hotels[0].Name);
        }

        [Fact]
        public async Task GetHotels_PagesDoNotOverlapAndCoverEverything()
        {
            await AddHotelsAsync(25);
            var client = Fixture.CreateAnonymousClient();

            var names = new List<string>();
            for (var page = 1; page <= 3; page++)
            {
                var items = await client.GetFromJsonAsync<List<HotelDto>>($"/api/hotels?page={page}&pageSize=10", Ct);
                names.AddRange(items!.Select(h => h.Name));
            }

            Assert.Equal(25, names.Count);
            Assert.Equal(25, names.Distinct().Count());
            Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal), names);
        }

        [Fact]
        public async Task GetHotels_PageBeyondTheEnd_ReturnsEmptyListWithTheTotal()
        {
            await AddHotelsAsync(3);

            var response = await Fixture.CreateAnonymousClient().GetAsync("/api/hotels?page=5&pageSize=10", Ct);
            var hotels = await response.Content.ReadFromJsonAsync<List<HotelDto>>(Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Empty(hotels!);
            Assert.Equal(3, Total(response));
        }

        [Theory]
        [InlineData("page=0")]
        [InlineData("page=-1")]
        [InlineData("pageSize=0")]
        [InlineData("pageSize=101")]
        [InlineData("page=100001")]
        [InlineData("page=abc")]
        public async Task GetHotels_InvalidPaging_ReturnsBadRequest(string query)
        {
            var response = await Fixture.CreateAnonymousClient().GetAsync($"/api/hotels?{query}", Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task GetHotels_PageSizeAtTheMaximum_IsAccepted()
        {
            await AddHotelsAsync(3);

            var response = await Fixture.CreateAnonymousClient().GetAsync("/api/hotels?pageSize=100", Ct);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        [Fact]
        public async Task GetRoomTypes_FilterAndPaging_WorkTogether()
        {
            var hotelId = await Data.AddHotelAsync();
            for (var i = 0; i < 5; i++)
            {
                await Data.AddRoomTypeAsync(rooms: 0, hotelId: hotelId);
            }
            await Data.AddRoomTypeAsync(rooms: 0);

            var response = await Fixture.CreateAnonymousClient().GetAsync($"/api/roomtypes?hotelId={hotelId}&pageSize=2", Ct);
            var items = await response.Content.ReadFromJsonAsync<List<booking.DTOs.RoomTypes.RoomTypeDto>>(Ct);

            Assert.Equal(2, items!.Count);
            Assert.Equal(5, Total(response));
        }

        [Fact]
        public async Task GetRooms_AdminPaging_ReturnsPageAndTotal()
        {
            var admin = await Data.AddAdminAsync();
            await Data.AddRoomTypeAsync(rooms: 7);

            var response = await Fixture.CreateClientFor(admin).GetAsync("/api/rooms?pageSize=3&page=3", Ct);
            var items = await response.Content.ReadFromJsonAsync<List<booking.DTOs.Rooms.RoomDto>>(Ct);

            Assert.Single(items!);
            Assert.Equal(7, Total(response));
        }

        [Fact]
        public async Task MyBookings_Paging_ReturnsOnlyOwnBookingsNewestFirstWithOwnTotal()
        {
            var guest = await Data.AddUserAsync();
            var other = await Data.AddUserAsync();
            var room = await Data.AddRoomTypeAsync(rooms: 10);
            for (var i = 0; i < 5; i++)
            {
                Fixture.Time.Advance(TimeSpan.FromMinutes(1));
                await Data.AddBookingAsync(guest, room.Id, Today.AddDays(5 + i), Today.AddDays(6 + i));
            }
            await Data.AddBookingAsync(other, room.Id, Today.AddDays(5), Today.AddDays(6));

            var first = await Fixture.CreateClientFor(guest).GetAsync("/api/bookings/my?pageSize=2", Ct);
            var second = await Fixture.CreateClientFor(guest).GetAsync("/api/bookings/my?pageSize=2&page=2", Ct);
            var firstItems = await first.Content.ReadFromJsonAsync<List<BookingDto>>(Ct);
            var secondItems = await second.Content.ReadFromJsonAsync<List<BookingDto>>(Ct);

            Assert.Equal(5, Total(first));
            Assert.Equal(2, firstItems!.Count);
            Assert.Equal(2, secondItems!.Count);
            Assert.True(firstItems[1].CreatedAt > secondItems[0].CreatedAt);
            Assert.Empty(firstItems.Select(b => b.Id).Intersect(secondItems.Select(b => b.Id)));
        }

        [Fact]
        public async Task MyBookings_InvalidPaging_ReturnsBadRequest()
        {
            var guest = await Data.AddUserAsync();

            var response = await Fixture.CreateClientFor(guest).GetAsync("/api/bookings/my?pageSize=500", Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
}
