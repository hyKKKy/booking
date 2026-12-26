using System.Net;
using System.Net.Http.Json;
using booking.DTOs.Search;
using booking.Entities.Enums;
using booking.IntegrationTests.Infrastructure;

namespace booking.IntegrationTests
{
    public class SearchTests(ApiFixture fixture) : IntegrationTestBase(fixture)
    {
        private async Task<HttpResponseMessage> SearchAsync(
            string city, DateOnly checkIn, DateOnly checkOut, int guests = 2, HttpClient? client = null) =>
            await (client ?? Fixture.CreateAnonymousClient()).GetAsync(
                $"/api/search/room-types?city={Uri.EscapeDataString(city)}&checkIn={checkIn:yyyy-MM-dd}&checkOut={checkOut:yyyy-MM-dd}&guests={guests}",
                Ct);

        private static async Task<List<RoomTypeSearchResultDto>> ReadAsync(HttpResponseMessage response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<List<RoomTypeSearchResultDto>>(Ct))!;
        }

        private async Task<Guid> AddHotelInAsync(string city, string name = "Hotel")
        {
            var hotelId = Guid.Empty;
            await Fixture.WithDbAsync(async context =>
            {
                var hotel = new Entities.Hotel { Name = name, Address = "Main street 1", City = city };
                context.Hotels.Add(hotel);
                await context.SaveChangesAsync();
                hotelId = hotel.Id;
            });
            return hotelId;
        }

        private async Task AddReviewAsync(RoomTypeSeed room, int rating, bool hidden = false)
        {
            var guest = await Data.AddUserAsync();
            var booking = await Data.AddBookingAsync(guest, room.Id, Today.AddDays(-3), Today.AddDays(-2), Status.CheckedOut);
            await Fixture.WithDbAsync(async context =>
            {
                context.Reviews.Add(new Entities.Review
                {
                    BookingId = booking.Id,
                    HotelId = room.HotelId,
                    UserId = guest.Id,
                    Rating = rating,
                    Hidden = hidden
                });
                await context.SaveChangesAsync(Ct);
            });
        }

        [Fact]
        public async Task Search_ShowsTheAverageOfVisibleReviews_AndNoneForAHotelWithoutThem()
        {
            var rated = await Data.AddRoomTypeAsync(hotelId: await AddHotelInAsync("Lviv", "Rated"));
            var unrated = await Data.AddRoomTypeAsync(hotelId: await AddHotelInAsync("Lviv", "Unrated"));
            await AddReviewAsync(rated, 5);
            await AddReviewAsync(rated, 4);
            await AddReviewAsync(rated, 4);
            await AddReviewAsync(rated, 1, hidden: true);

            var results = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(10), Today.AddDays(11)));

            var first = results.Single(r => r.RoomTypeId == rated.Id);
            var second = results.Single(r => r.RoomTypeId == unrated.Id);
            Assert.Equal((3, 4.3m), (first.ReviewCount, first.AverageRating));
            Assert.Equal((0, (decimal?)null), (second.ReviewCount, second.AverageRating));
        }

        [Fact]
        public async Task Search_Anonymous_ReturnsAvailableRoomTypeWithPerNightPrices()
        {
            var hotel = await AddHotelInAsync("Lviv", "Crown");
            var room = await Data.AddRoomTypeAsync(rooms: 2, basePrice: 100m, hotelId: hotel);
            var checkIn = Today.AddDays(10);
            await Data.AddPriceOverrideAsync(room.Id, checkIn.AddDays(1), 250m);

            var results = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(3)));

            var found = Assert.Single(results);
            Assert.Equal(room.Id, found.RoomTypeId);
            Assert.Equal("Crown", found.HotelName);
            Assert.Equal(2, found.AvailableRooms);
            Assert.Equal(450m, found.TotalPrice);
            Assert.Equal([100m, 250m, 100m], found.Nights.Select(n => n.Price));
            Assert.Equal([checkIn, checkIn.AddDays(1), checkIn.AddDays(2)], found.Nights.Select(n => n.Date));
        }

        [Fact]
        public async Task Search_CityDiffersInCase_StillMatches()
        {
            var hotel = await AddHotelInAsync("Lviv");
            await Data.AddRoomTypeAsync(hotelId: hotel);

            var results = await ReadAsync(await SearchAsync("lVIV", Today.AddDays(5), Today.AddDays(6)));

            Assert.Single(results);
        }

        [Theory]
        // Escapes keep the repository English-only: "Lviv" / "lviv" and "Kyiv" / "KYIV" in Ukrainian.
        [InlineData("\u041B\u044C\u0432\u0456\u0432", "\u043B\u044C\u0432\u0456\u0432")]
        [InlineData("\u041A\u0438\u0457\u0432", "\u041A\u0418\u0407\u0412")]
        public async Task Search_CyrillicCity_MatchesIgnoringCase(string stored, string searched)
        {
            var hotel = await AddHotelInAsync(stored);
            await Data.AddRoomTypeAsync(hotelId: hotel);

            var results = await ReadAsync(await SearchAsync(searched, Today.AddDays(5), Today.AddDays(6)));

            Assert.Single(results);
        }

        [Fact]
        public async Task Search_CityWithSurroundingSpaces_IsTrimmed()
        {
            var hotel = await AddHotelInAsync("Lviv");
            await Data.AddRoomTypeAsync(hotelId: hotel);

            var results = await ReadAsync(await SearchAsync("  Lviv ", Today.AddDays(5), Today.AddDays(6)));

            Assert.Single(results);
        }

        [Fact]
        public async Task Search_OtherCity_IsNotReturned()
        {
            var hotel = await AddHotelInAsync("Kyiv");
            await Data.AddRoomTypeAsync(hotelId: hotel);

            var results = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6)));

            Assert.Empty(results);
        }

        [Fact]
        public async Task Search_RoomTypeTooSmallForTheGuests_IsNotReturned()
        {
            var hotel = await AddHotelInAsync("Lviv");
            await Data.AddRoomTypeAsync(hotelId: hotel); // capacity 2

            var forTwo = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6), guests: 2));
            var forThree = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6), guests: 3));

            Assert.Single(forTwo);
            Assert.Empty(forThree);
        }

        [Fact]
        public async Task Search_RoomTypeWithoutRooms_IsNotReturned()
        {
            var hotel = await AddHotelInAsync("Lviv");
            await Data.AddRoomTypeAsync(rooms: 0, hotelId: hotel);

            var results = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6)));

            Assert.Empty(results);
        }

        [Fact]
        public async Task Search_SoldOutOnOneNight_IsNotReturned()
        {
            var guest = await Data.AddUserAsync();
            var hotel = await AddHotelInAsync("Lviv");
            var room = await Data.AddRoomTypeAsync(rooms: 1, hotelId: hotel);
            var checkIn = Today.AddDays(10);
            await Data.AddBookingAsync(guest, room.Id, checkIn.AddDays(2), checkIn.AddDays(3));

            var wholeStay = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(4)));
            var untilTheBusyNight = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(2)));

            Assert.Empty(wholeStay);
            Assert.Single(untilTheBusyNight);
        }

        [Fact]
        public async Task Search_StaysTouchOnCheckOutDay_RoomIsStillAvailable()
        {
            var guest = await Data.AddUserAsync();
            var hotel = await AddHotelInAsync("Lviv");
            var room = await Data.AddRoomTypeAsync(rooms: 1, hotelId: hotel);
            var checkIn = Today.AddDays(10);
            await Data.AddBookingAsync(guest, room.Id, checkIn.AddDays(-2), checkIn);

            var results = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(2)));

            Assert.Single(results);
        }

        [Fact]
        public async Task Search_PartlyBooked_ReportsHowManyRoomsAreLeft()
        {
            var guest = await Data.AddUserAsync();
            var hotel = await AddHotelInAsync("Lviv");
            var room = await Data.AddRoomTypeAsync(rooms: 3, hotelId: hotel);
            var checkIn = Today.AddDays(10);
            await Data.AddBookingAsync(guest, room.Id, checkIn, checkIn.AddDays(2));
            await Data.AddBookingAsync(guest, room.Id, checkIn.AddDays(1), checkIn.AddDays(3), Status.Confirmed);

            var results = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(3)));

            Assert.Equal(1, Assert.Single(results).AvailableRooms); // night 2 has two bookings
        }

        [Theory]
        [InlineData(Status.Cancelled)]
        [InlineData(Status.CheckedOut)]
        public async Task Search_InactiveBookings_DoNotTakeRooms(Status status)
        {
            var guest = await Data.AddUserAsync();
            var hotel = await AddHotelInAsync("Lviv");
            var room = await Data.AddRoomTypeAsync(rooms: 1, hotelId: hotel);
            var checkIn = Today.AddDays(10);
            await Data.AddBookingAsync(guest, room.Id, checkIn, checkIn.AddDays(2), status);

            var results = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(2)));

            Assert.Single(results);
        }

        [Fact]
        public async Task Search_SeveralResults_AreSortedByTotalPriceThenName()
        {
            var cheapHotel = await AddHotelInAsync("Lviv", "Alpha");
            var dearHotel = await AddHotelInAsync("Lviv", "Beta");
            var dear = await Data.AddRoomTypeAsync(basePrice: 300m, hotelId: dearHotel);
            var cheap = await Data.AddRoomTypeAsync(basePrice: 100m, hotelId: cheapHotel);
            var middle = await Data.AddRoomTypeAsync(basePrice: 200m, hotelId: cheapHotel);

            var results = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6)));

            Assert.Equal([cheap.Id, middle.Id, dear.Id], results.Select(r => r.RoomTypeId));
        }

        [Fact]
        public async Task Search_EqualPrices_AreSortedByHotelThenRoomTypeName()
        {
            var second = await AddHotelInAsync("Lviv", "Beta");
            var first = await AddHotelInAsync("Lviv", "Alpha");
            var betaSuite = await Data.AddRoomTypeAsync(basePrice: 100m, hotelId: second);
            var alphaDouble = await Data.AddRoomTypeAsync(basePrice: 100m, hotelId: first);
            var alphaAttic = await Data.AddRoomTypeAsync(basePrice: 100m, hotelId: first);
            await Fixture.WithDbAsync(async context =>
            {
                (await context.RoomTypes.FindAsync([alphaDouble.Id], Ct))!.Name = "Double";
                (await context.RoomTypes.FindAsync([alphaAttic.Id], Ct))!.Name = "Attic";
                (await context.RoomTypes.FindAsync([betaSuite.Id], Ct))!.Name = "Suite";
                await context.SaveChangesAsync(Ct);
            });

            var results = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6)));

            Assert.Equal([alphaAttic.Id, alphaDouble.Id, betaSuite.Id], results.Select(r => r.RoomTypeId));
        }

        [Fact]
        public async Task Search_MoreRoomTypesThanTheLimit_ReturnsTheCheapestOnes()
        {
            var hotel = await AddHotelInAsync("Lviv");
            await Fixture.WithDbAsync(async context =>
            {
                for (var i = 1; i <= 105; i++)
                {
                    var roomType = new Entities.RoomType
                    {
                        Name = $"Type {i}",
                        Capacity = 2,
                        BasePrice = i,
                        HotelId = hotel
                    };
                    roomType.Rooms.Add(new Entities.Room { Number = "1" });
                    context.RoomTypes.Add(roomType);
                }

                await context.SaveChangesAsync(Ct);
            });

            var results = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6)));

            Assert.Equal(Services.Search.SearchService.MaxResults, results.Count);
            Assert.Equal(1m, results[0].TotalPrice);
            Assert.Equal(100m, results[^1].TotalPrice);
        }

        [Fact]
        public async Task Search_AfterBookingTheLastRoom_RoomTypeDisappears()
        {
            var guest = await Data.AddUserAsync();
            var hotel = await AddHotelInAsync("Lviv");
            var room = await Data.AddRoomTypeAsync(rooms: 1, hotelId: hotel);
            var checkIn = Today.AddDays(10);

            var before = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(2)));
            await PostBookingAsync(Fixture.CreateClientFor(guest), room.Id, checkIn, checkIn.AddDays(2));
            var after = await ReadAsync(await SearchAsync("Lviv", checkIn, checkIn.AddDays(2)));

            Assert.Single(before);
            Assert.Empty(after);
        }

        [Fact]
        public async Task Search_SignedInUser_GetsTheSameAnswer()
        {
            var hotel = await AddHotelInAsync("Lviv");
            await Data.AddRoomTypeAsync(hotelId: hotel);
            var client = Fixture.CreateClientFor(await Data.AddUserAsync());

            var results = await ReadAsync(await SearchAsync("Lviv", Today.AddDays(5), Today.AddDays(6), client: client));

            Assert.Single(results);
        }

        [Theory]
        [InlineData(-1, 2, 2)] // starts in the past
        [InlineData(2, 2, 2)] // no nights
        [InlineData(3, 1, 2)] // check-out before check-in
        [InlineData(1, 32, 2)] // 31 nights
        [InlineData(1, 2, 0)] // no guests
        [InlineData(1, 2, 11)] // more guests than any room holds
        public async Task Search_InvalidInput_ReturnsBadRequest(int checkInOffset, int checkOutOffset, int guests)
        {
            var response = await SearchAsync("Lviv", Today.AddDays(checkInOffset), Today.AddDays(checkOutOffset), guests);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Theory]
        [InlineData("")]
        [InlineData("L")]
        [InlineData(" L ")]
        [InlineData("   ")]
        public async Task Search_BadCity_ReturnsBadRequest(string city)
        {
            var response = await SearchAsync(city, Today.AddDays(1), Today.AddDays(2));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task Search_MissingParameters_ReturnsBadRequest()
        {
            var response = await Fixture.CreateAnonymousClient().GetAsync("/api/search/room-types?city=Lviv", Ct);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }
}
