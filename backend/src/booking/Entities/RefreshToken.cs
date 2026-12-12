namespace booking.Entities
{
    // Only the SHA-256 hash of a refresh token is stored: a database leak gives no usable tokens.
    public class RefreshToken
    {
        public Guid Id { get; set; }
        public Guid UserId { get; set; }

        // All tokens that descend from one login share a family, so they can be revoked together.
        public Guid FamilyId { get; set; }

        public required string TokenHash { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }

        // Set at login and copied on every rotation: no token of the family lives past this moment.
        public DateTimeOffset FamilyExpiresAt { get; set; }

        // Set when the token was exchanged for a new one. Presenting it again is reuse.
        public DateTimeOffset? UsedAt { get; set; }
        public DateTimeOffset? RevokedAt { get; set; }
    }
}
