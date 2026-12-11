using booking.Common;
using booking.Domain;
using Microsoft.Extensions.Time.Testing;

namespace booking.UnitTests
{
    public class StayRulesTests
    {
        private readonly FakeTimeProvider _time = new(new DateTimeOffset(2030, 3, 10, 12, 0, 0, TimeSpan.Zero));

        private DateOnly Today => StayRules.Today(_time);

        [Fact]
        public void Nights_Stay_ExcludesCheckOutDay()
        {
            var nights = StayRules.Nights(new DateOnly(2030, 3, 30), new DateOnly(2030, 4, 2));

            Assert.Equal(
                [new DateOnly(2030, 3, 30), new DateOnly(2030, 3, 31), new DateOnly(2030, 4, 1)],
                nights);
        }

        [Theory]
        [InlineData(0, 1)]
        [InlineData(0, StayRules.MaxNights)]
        [InlineData(100, 103)]
        public void Validate_AllowedStay_Succeeds(int checkInOffset, int checkOutOffset)
        {
            var result = StayRules.Validate(Today.AddDays(checkInOffset), Today.AddDays(checkOutOffset), Today);

            Assert.True(result.IsSuccess);
        }

        [Theory]
        [InlineData(1, 1)] // no nights
        [InlineData(3, 1)] // check-out before check-in
        [InlineData(0, StayRules.MaxNights + 1)]
        [InlineData(-1, 2)] // starts yesterday
        public void Validate_ForbiddenStay_FailsValidation(int checkInOffset, int checkOutOffset)
        {
            var result = StayRules.Validate(Today.AddDays(checkInOffset), Today.AddDays(checkOutOffset), Today);

            Assert.False(result.IsSuccess);
            Assert.Equal(ErrorType.Validation, result.Error!.Type);
        }

        [Fact]
        public void Validate_AfterMidnightUtc_YesterdayIsNoLongerBookable()
        {
            var checkIn = Today;
            Assert.True(StayRules.Validate(checkIn, checkIn.AddDays(1), Today).IsSuccess);

            _time.Advance(TimeSpan.FromHours(12));

            Assert.False(StayRules.Validate(checkIn, checkIn.AddDays(1), Today).IsSuccess);
        }

        [Fact]
        public void Today_LocalTimeAheadOfUtc_UsesUtcDate()
        {
            var time = new FakeTimeProvider(new DateTimeOffset(2030, 3, 11, 1, 0, 0, TimeSpan.FromHours(3)));

            Assert.Equal(new DateOnly(2030, 3, 10), StayRules.Today(time));
        }
    }
}
