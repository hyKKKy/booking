using booking.Common;

namespace booking.Domain
{
    // A stay is the half-open interval [checkIn, checkOut): the check-out day is not a night.
    public static class StayRules
    {
        public const int MaxNights = 30;

        public static IEnumerable<DateOnly> Nights(DateOnly checkIn, DateOnly checkOut)
        {
            for (var night = checkIn; night < checkOut; night = night.AddDays(1))
            {
                yield return night;
            }
        }

        // "Today" is the UTC date until hotels get their own time zone.
        public static DateOnly Today(TimeProvider timeProvider) =>
            DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        public static Result Validate(DateOnly checkIn, DateOnly checkOut, DateOnly today)
        {
            if (checkOut <= checkIn)
            {
                return Result.Failure(ErrorType.Validation, "Check-out must be after check-in.");
            }

            if (checkOut.DayNumber - checkIn.DayNumber > MaxNights)
            {
                return Result.Failure(ErrorType.Validation, $"A stay cannot be longer than {MaxNights} nights.");
            }

            if (checkIn < today)
            {
                return Result.Failure(ErrorType.Validation, "Check-in cannot be in the past.");
            }

            return Result.Success();
        }
    }
}
