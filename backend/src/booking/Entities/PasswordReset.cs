namespace booking.Entities
{
    // The one open password reset link of an account. A new one replaces it.
    public class PasswordReset
    {
        public Guid UserId { get; set; }

        // Only the SHA-256 hash is stored.
        public required string TokenHash { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
    }
}
