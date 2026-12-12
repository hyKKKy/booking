using booking.Data;
using booking.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Auth
{
    public class LoginService(
        AppDbContext context,
        UserManager<User> userManager,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider) : ILoginService
    {
        public async Task<User?> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is null || !await TryTakeAttemptAsync(user.Id, cancellationToken))
            {
                // Same work as a real check, so timing does not say whether the account exists or is locked.
                passwordHasher.SpendVerificationTime(password);
                return null;
            }

            if (!await userManager.CheckPasswordAsync(user, password))
            {
                return null;
            }

            await context.Users
                .Where(u => u.Id == user.Id)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(u => u.AccessFailedCount, 0).SetProperty(u => u.LockoutEnd, (DateTimeOffset?)null),
                    cancellationToken);
            return user;
        }

        // Counts the attempt BEFORE the password is checked, in one UPDATE statement. Parallel guesses
        // therefore cannot all slip through before the counter catches up. A correct password resets it.
        private async Task<bool> TryTakeAttemptAsync(Guid userId, CancellationToken cancellationToken)
        {
            var now = timeProvider.GetUtcNow();
            var lockedUntil = now + AuthLimits.LockoutDuration;
            var updated = await context.Users
                .Where(u => u.Id == userId && (u.LockoutEnd == null || u.LockoutEnd <= now))
                .ExecuteUpdateAsync(
                    set => set
                        // A lockout that has run out starts a new count.
                        .SetProperty(u => u.AccessFailedCount, u => u.LockoutEnd != null ? 1 : u.AccessFailedCount + 1)
                        .SetProperty(
                            u => u.LockoutEnd,
                            u => u.LockoutEnd == null && u.AccessFailedCount + 1 >= AuthLimits.MaxFailedLogins
                                ? lockedUntil
                                : (DateTimeOffset?)null),
                    cancellationToken);
            return updated == 1;
        }
    }
}
