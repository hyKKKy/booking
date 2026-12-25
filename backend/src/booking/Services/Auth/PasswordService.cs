using System.Security.Cryptography;
using System.Text;
using booking.Common;
using booking.Data;
using booking.Entities;
using booking.Entities.Enums;
using booking.Services.Audit;
using booking.Services.Email;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace booking.Services.Auth
{
    public class PasswordService(
        AppDbContext context,
        UserManager<User> userManager,
        ILoginService loginService,
        IEmailOutbox outbox,
        IAuditLog audit,
        IOptions<EmailOptions> options,
        TimeProvider time) : IPasswordService
    {
        private const string InvalidLink = "This password reset link is not valid or has expired.";
        private const string WrongPassword = "The current password is incorrect.";

        public async Task RequestResetAsync(string email, CancellationToken cancellationToken)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user is null)
            {
                return;
            }

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            // Also one request for an account at a time: there is a single row per account to replace.
            await LockUserAsync(user.Id, cancellationToken);

            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var (subject, body) = EmailTemplates.PasswordReset(options.Value.WebBaseUrl, token);
            // At the daily limit for the address nothing is queued, and nothing is said either.
            if (!await outbox.EnqueueAsync(email, EmailKind.PasswordReset, subject, body, cancellationToken))
            {
                return;
            }

            await context.PasswordResets.Where(r => r.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
            context.PasswordResets.Add(new PasswordReset
            {
                UserId = user.Id,
                TokenHash = Hash(token),
                ExpiresAt = time.GetUtcNow() + EmailLimits.PasswordResetLinkLifetime
            });
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        public async Task<Result> ResetAsync(string token, string newPassword, CancellationToken cancellationToken)
        {
            var hash = Hash(token);
            var now = time.GetUtcNow();
            var userId = await context.PasswordResets
                .Where(r => r.TokenHash == hash && r.ExpiresAt > now)
                .Select(r => (Guid?)r.UserId)
                .FirstOrDefaultAsync(cancellationToken);
            if (userId is null)
            {
                return Result.Failure(ErrorType.Validation, InvalidLink);
            }

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await LockUserAsync(userId.Value, cancellationToken);
            // Deleting is what takes the link, so it works once even if two requests arrive together.
            int taken = await context.PasswordResets
                .Where(r => r.UserId == userId && r.TokenHash == hash && r.ExpiresAt > now)
                .ExecuteDeleteAsync(cancellationToken);
            if (taken != 1)
            {
                return Result.Failure(ErrorType.Validation, InvalidLink);
            }

            var user = await userManager.FindByIdAsync(userId.Value.ToString());
            if (user is null)
            {
                return Result.Failure(ErrorType.Validation, InvalidLink);
            }

            // The link reached the mailbox, so the address is the owner's, whatever happened before.
            user.EmailConfirmed = true;
            user.AccessFailedCount = 0;
            user.LockoutEnd = null;
            await SetPasswordAsync(user, newPassword, AuditActions.PasswordReset, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        public async Task<Result> ChangeAsync(
            Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
        {
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return Result.Failure(ErrorType.NotFound, "There is no such account.");
            }

            // Guesses of the current password count towards the same lockout as sign-in attempts.
            if (await loginService.CheckCredentialsAsync(user.Email!, currentPassword, cancellationToken) is null)
            {
                return Result.Failure(ErrorType.Validation, WrongPassword);
            }

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await LockUserAsync(userId, cancellationToken);
            // Read again under the lock: another change may have finished in between.
            user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return Result.Failure(ErrorType.NotFound, "There is no such account.");
            }

            await SetPasswordAsync(user, newPassword, AuditActions.PasswordChanged, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        // Must run inside a transaction that holds the user's lock. New security stamp and no live refresh
        // token: whoever knew the old password is signed out (an access token still lasts up to 15 minutes).
        private async Task SetPasswordAsync(
            User user, string newPassword, string auditAction, CancellationToken cancellationToken)
        {
            user.PasswordHash = userManager.PasswordHasher.HashPassword(user, newPassword);
            user.SecurityStamp = Guid.NewGuid().ToString();
            var result = await userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException("The password could not be saved.");
            }

            var now = time.GetUtcNow();
            await context.RefreshTokens
                .Where(t => t.UserId == user.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);
            // Any other open link would let a second person set the password again.
            await context.PasswordResets.Where(r => r.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
            // The person who set it is the account itself: a reset needs only the link, a change a session.
            audit.Record(user.Id, auditAction, AuditTargets.User, user.Id);
            await context.SaveChangesAsync(cancellationToken);
        }

        private Task LockUserAsync(Guid userId, CancellationToken cancellationToken) =>
            context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Users" WHERE "Id" = {userId} FOR NO KEY UPDATE""", cancellationToken);

        private static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
