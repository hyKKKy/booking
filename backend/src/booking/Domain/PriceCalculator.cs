namespace booking.Domain
{
    public readonly record struct NightPrice(DateOnly Date, decimal Price);

    public static class PriceCalculator
    {
        public static IReadOnlyList<NightPrice> Nightly(
            decimal basePrice,
            IReadOnlyDictionary<DateOnly, decimal> overrides,
            DateOnly checkIn,
            DateOnly checkOut)
        {
            return StayRules.Nights(checkIn, checkOut)
                .Select(night => new NightPrice(night, overrides.TryGetValue(night, out var price) ? price : basePrice))
                .ToList();
        }

        public static decimal Total(
            decimal basePrice,
            IReadOnlyDictionary<DateOnly, decimal> overrides,
            DateOnly checkIn,
            DateOnly checkOut)
        {
            return Nightly(basePrice, overrides, checkIn, checkOut).Sum(n => n.Price);
        }
    }
}
