namespace booking.Domain
{
    public static class RatingRules
    {
        // One decimal, the same wherever an average is shown, so the pages never disagree.
        public static decimal? Average(double? mean) =>
            mean is null ? null : decimal.Round((decimal)mean.Value, 1);
    }
}
