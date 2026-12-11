using booking.Domain;

namespace booking.UnitTests
{
    public class PriceCalculatorTests
    {
        private static readonly DateOnly CheckIn = new(2030, 5, 1);

        [Fact]
        public void Total_NoOverrides_ChargesBasePricePerNight()
        {
            var total = PriceCalculator.Total(100.10m, new Dictionary<DateOnly, decimal>(), CheckIn, CheckIn.AddDays(3));

            Assert.Equal(300.30m, total);
        }

        [Fact]
        public void Total_OverrideOnOneNight_ReplacesBasePriceForThatNightOnly()
        {
            var overrides = new Dictionary<DateOnly, decimal> { [CheckIn.AddDays(1)] = 250m };

            var total = PriceCalculator.Total(100m, overrides, CheckIn, CheckIn.AddDays(3));

            Assert.Equal(450m, total);
        }

        [Fact]
        public void Nightly_OverrideOnOneNight_ListsEveryNightWithItsPrice()
        {
            var overrides = new Dictionary<DateOnly, decimal> { [CheckIn.AddDays(1)] = 250m };

            var nights = PriceCalculator.Nightly(100m, overrides, CheckIn, CheckIn.AddDays(3));

            Assert.Equal(
                [
                    new NightPrice(CheckIn, 100m),
                    new NightPrice(CheckIn.AddDays(1), 250m),
                    new NightPrice(CheckIn.AddDays(2), 100m)
                ],
                nights);
        }

        [Fact]
        public void Total_OverrideOnCheckOutDay_IsNotCharged()
        {
            var overrides = new Dictionary<DateOnly, decimal> { [CheckIn.AddDays(2)] = 999m };

            var total = PriceCalculator.Total(100m, overrides, CheckIn, CheckIn.AddDays(2));

            Assert.Equal(200m, total);
        }
    }
}
