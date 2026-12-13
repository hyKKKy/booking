namespace booking.Entities
{
    // The one open confirmation link of an account. A new one replaces it.
    public class EmailConfirmation
    {
        public Guid UserId { get; set; }

        // Only the SHA-256 hash is stored.
        public required string TokenHash { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
    }
}
