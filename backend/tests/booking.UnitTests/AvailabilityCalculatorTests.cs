using booking.Domain;

namespace booking.UnitTests
{
    public class AvailabilityCalculatorTests
    {
        private static readonly DateOnly Day = new(2030, 6, 10);

        private static Dictionary<DateOnly, int> Free(params (int Offset, int Left)[] nights) =>
            nights.ToDictionary(n => Day.AddDays(n.Offset), n => n.Left);

        [Fact]
        public void AvailableRooms_NoCounters_ReturnsRoomCount()
        {
            Assert.Equal(3, AvailabilityCalculator.AvailableRooms(3, Free(), Day, Day.AddDays(2)));
        }

        [Fact]
        public void AvailableRooms_TheFullestNightDecides()
        {
            var free = Free((0, 2), (1, 1), (2, 3));

            Assert.Equal(1, AvailabilityCalculator.AvailableRooms(4, free, Day, Day.AddDays(3)));
        }

        [Theory]
        [InlineData(-1)] // the night before
        [InlineData(3)] // the check-out day is not a night of this stay
        public void AvailableRooms_FullNightOutsideTheStay_IsIgnored(int offset)
        {
            Assert.Equal(2, AvailabilityCalculator.AvailableRooms(2, Free((offset, 0)), Day, Day.AddDays(3)));
        }

        [Fact]
        public void AvailableRooms_SoldOutLastNight_ReturnsZero()
        {
            Assert.Equal(0, AvailabilityCalculator.AvailableRooms(2, Free((2, 0)), Day, Day.AddDays(3)));
        }
    }
}
