using Microsoft.EntityFrameworkCore;

namespace booking.Data
{
    public static class EmailConfirmationExtensions
    {
        // Read from the database, not from the token: an access token outlives the confirmation.
        public static Task<bool> IsEmailConfirmedAsync(
            this AppDbContext context, Guid userId, CancellationToken cancellationToken) =>
            context.Users.AnyAsync(u => u.Id == userId && u.EmailConfirmed, cancellationToken);
    }
}
