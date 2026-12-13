namespace booking.Common
{
    // The refusal of actions that need a confirmed email, with a code clients can act on.
    public static class EmailNotConfirmed
    {
        public const string Code = "email.not_confirmed";
        public const string Message = "Confirm your email address first.";

        public static IReadOnlyDictionary<string, object?> Details { get; } =
            new Dictionary<string, object?> { ["code"] = Code };
    }
}
