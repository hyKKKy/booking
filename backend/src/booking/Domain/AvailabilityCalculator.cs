namespace booking.Domain
{
    public readonly record struct Stay(DateOnly CheckIn, DateOnly CheckOut);

    public static class AvailabilityCalculator
    {
        // The busiest single night decides. Counting overlapping bookings instead would be wrong:
        // two back-to-back stays both overlap a longer request but only ever need one room.
        public static int PeakOccupancy(IReadOnlyCollection<Stay> stays, DateOnly checkIn, DateOnly checkOut)
        {
            return StayRules.Nights(checkIn, checkOut)
                .Select(night => stays.Count(s => s.CheckIn <= night && night < s.CheckOut))
                .DefaultIfEmpty(0)
                .Max();
        }

        public static int AvailableRooms(
            int roomCount,
            IReadOnlyCollection<Stay> stays,
            DateOnly checkIn,
            DateOnly checkOut)
        {
            return Math.Max(roomCount - PeakOccupancy(stays, checkIn, checkOut), 0);
        }
    }
}
