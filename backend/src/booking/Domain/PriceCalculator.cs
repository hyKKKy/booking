namespace booking.Domain
{
    public static class PriceCalculator
    {
        public static decimal Total(
            decimal basePrice,
            IReadOnlyDictionary<DateOnly, decimal> overrides,
            DateOnly checkIn,
            DateOnly checkOut)
        {
            return StayRules.Nights(checkIn, checkOut)
                .Sum(night => overrides.TryGetValue(night, out var price) ? price : basePrice);
        }
    }
}
