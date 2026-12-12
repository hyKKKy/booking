namespace booking.Domain
{
    public static class AvailabilityCalculator
    {
        // The fullest single night decides. A night without a stored counter has every room free.
        public static int AvailableRooms(
            int roomCount,
            IReadOnlyDictionary<DateOnly, int> freeByNight,
            DateOnly checkIn,
            DateOnly checkOut)
        {
            var free = StayRules.Nights(checkIn, checkOut)
                .Select(night => freeByNight.TryGetValue(night, out var left) ? left : roomCount)
                .DefaultIfEmpty(0)
                .Min();
            return Math.Max(free, 0);
        }
    }
}
