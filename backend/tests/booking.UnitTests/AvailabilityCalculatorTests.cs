using booking.Domain;

namespace booking.UnitTests
{
    public class AvailabilityCalculatorTests
    {
        private static readonly DateOnly Day = new(2030, 6, 10);

        private static Stay StayOf(int from, int to) => new(Day.AddDays(from), Day.AddDays(to));

        [Fact]
        public void AvailableRooms_NoBookings_ReturnsRoomCount()
        {
            Assert.Equal(3, AvailabilityCalculator.AvailableRooms(3, [], Day, Day.AddDays(2)));
        }

        [Theory]
        [InlineData(-2, 0)] // leaves on our check-in day
        [InlineData(3, 5)] // arrives on our check-out day
        public void AvailableRooms_AdjacentStay_DoesNotOccupyOurNights(int from, int to)
        {
            Assert.Equal(1, AvailabilityCalculator.AvailableRooms(1, [StayOf(from, to)], Day, Day.AddDays(3)));
        }

        [Theory]
        [InlineData(-1, 1)] // overlaps the first night
        [InlineData(2, 4)] // overlaps the last night
        [InlineData(1, 2)] // inside
        [InlineData(-5, 10)] // covers
        public void AvailableRooms_OverlappingStay_OccupiesOneRoom(int from, int to)
        {
            Assert.Equal(1, AvailabilityCalculator.AvailableRooms(2, [StayOf(from, to)], Day, Day.AddDays(3)));
        }

        [Fact]
        public void AvailableRooms_BackToBackStays_NeedOnlyOneRoom()
        {
            Stay[] stays = [StayOf(0, 2), StayOf(2, 4)];

            Assert.Equal(1, AvailabilityCalculator.AvailableRooms(2, stays, Day, Day.AddDays(4)));
        }

        [Fact]
        public void AvailableRooms_OneFullNight_MakesWholeStayUnavailable()
        {
            Stay[] stays = [StayOf(1, 2), StayOf(1, 2)];

            Assert.Equal(0, AvailabilityCalculator.AvailableRooms(2, stays, Day, Day.AddDays(3)));
        }

        [Fact]
        public void AvailableRooms_MoreBookingsThanRooms_NeverNegative()
        {
            Stay[] stays = [StayOf(0, 1), StayOf(0, 1)];

            Assert.Equal(0, AvailabilityCalculator.AvailableRooms(1, stays, Day, Day.AddDays(1)));
        }
    }
}
