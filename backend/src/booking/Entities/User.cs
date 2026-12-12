using booking.Entities.Enums;
using Microsoft.AspNetCore.Identity;

namespace booking.Entities
{
    // Id, Email, PasswordHash and the lockout columns come from ASP.NET Core Identity.
    public class User : IdentityUser<Guid>
    {
        public required string Name { get; set; }
        public Role Role { get; set; } = Role.RegularUser;
        public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    }
}
