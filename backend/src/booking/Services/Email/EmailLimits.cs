namespace booking.Services.Email
{
    public static class EmailLimits
    {
        public static readonly TimeSpan ConfirmationLinkLifetime = TimeSpan.FromHours(24);

        // Short, because the link gives access to the account.
        public static readonly TimeSpan PasswordResetLinkLifetime = TimeSpan.FromHours(1);

        // Per address and kind of message, so that nobody can use the API to flood a mailbox.
        public const int PerRecipientPerDay = 5;

        public const int SubjectMax = 200;

        // How long after each failed attempt the next one is due. The message is given up after the last.
        public static readonly IReadOnlyList<TimeSpan> RetryDelays =
        [
            TimeSpan.FromMinutes(1),
            TimeSpan.FromMinutes(5),
            TimeSpan.FromMinutes(15),
            TimeSpan.FromHours(1),
            TimeSpan.FromHours(4)
        ];

        public static int MaxAttempts => RetryDelays.Count + 1;

        public const int BatchSize = 20;

        // Shorter than the shortest retry delay, which doubles as the sender's claim on the message.
        public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(45);

        // Sent and given-up records are kept this long. Must cover the daily limit above.
        public static readonly TimeSpan Retention = TimeSpan.FromDays(7);
    }
}
