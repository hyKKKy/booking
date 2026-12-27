using booking.Domain;
using Microsoft.Extensions.Time.Testing;

namespace booking.UnitTests
{
    public class HotelTimeZoneTests
    {
        [Theory]
        [InlineData("../../etc/passwd")]
        [InlineData("/etc/localtime")]
        [InlineData("C:\\Windows\\win.ini")]
        [InlineData("Europe/Nowhere")]
        public void IsValid_RefusesPathsAndUnknownNames(string id) => Assert.False(HotelTimeZone.IsValid(id));

        [Fact]
        public void IsValid_RefusesAnOverlongName() => Assert.False(HotelTimeZone.IsValid(new string('a', 100_000)));

        [Theory]
        [InlineData("UTC", 2030, 3, 10)]
        [InlineData("Pacific/Kiritimati", 2030, 3, 11)]
        [InlineData("Pacific/Pago_Pago", 2030, 3, 10)]
        [InlineData("Mars/Olympus", 2030, 3, 10)]
        public void Today_IsTheDateAtTheHotel(string zone, int year, int month, int day)
        {
            // 23:30 UTC on the 10th: already the 11th at UTC+14, still the 10th at UTC-11.
            var time = new FakeTimeProvider(new DateTimeOffset(2030, 3, 10, 23, 30, 0, TimeSpan.Zero));

            Assert.Equal(new DateOnly(year, month, day), HotelTimeZone.Today(time, zone));
        }

        [Fact]
        public void Today_AnOffsetOnTheClock_DoesNotChangeTheMoment()
        {
            var time = new FakeTimeProvider(new DateTimeOffset(2030, 3, 11, 1, 0, 0, TimeSpan.FromHours(3)));

            Assert.Equal(new DateOnly(2030, 3, 10), HotelTimeZone.Today(time, "UTC"));
        }

        [Theory]
        [InlineData("Europe/Kyiv", true)]
        [InlineData("UTC", true)]
        [InlineData("Mars/Olympus", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void IsValid_KnowsRealZonesOnly(string? zone, bool expected) =>
            Assert.Equal(expected, HotelTimeZone.IsValid(zone));

        [Fact]
        public void EarliestToday_IsTheDateAtUtcMinus12()
        {
            var time = new FakeTimeProvider(new DateTimeOffset(2030, 3, 10, 11, 0, 0, TimeSpan.Zero));

            Assert.Equal(new DateOnly(2030, 3, 9), HotelTimeZone.EarliestToday(time));
        }
    }
}
