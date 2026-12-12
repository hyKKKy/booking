using booking.Entities.Enums;

namespace booking.Entities
{
    // An offer of membership. Nobody joins a team until they accept it themselves.
    public class HotelInvitation
    {
        public Guid Id { get; set; }
        public Guid HotelId { get; set; }
        public Hotel Hotel { get; set; } = null!;

        // Lower case, as accounts store it. Only the account with this email can accept.
        public required string Email { get; set; }
        public MemberRole Role { get; set; }

        // Only the SHA-256 hash is stored. Emails are not verified, so knowing the address is not
        // enough: accepting also takes the link the owner passed on.
        public required string TokenHash { get; set; }

        public Guid InvitedByUserId { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
    }
}
