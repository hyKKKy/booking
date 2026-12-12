using booking.Entities.Enums;

namespace booking.Entities
{
    // A partner is a user with a membership: there is no global "partner" role.
    public class HotelMember
    {
        public Guid HotelId { get; set; }
        public Hotel Hotel { get; set; } = null!;
        public Guid UserId { get; set; }
        public User User { get; set; } = null!;
        public MemberRole Role { get; set; }
    }
}
