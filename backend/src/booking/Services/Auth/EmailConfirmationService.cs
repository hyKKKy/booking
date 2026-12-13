using System.Security.Cryptography;
using System.Text;
using booking.Common;
using booking.Data;
using booking.Entities;
using booking.Entities.Enums;
using booking.Services.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace booking.Services.Auth
{
    public class EmailConfirmationService(
        AppDbContext context,
        IEmailOutbox outbox,
        IOptions<EmailOptions> options,
        TimeProvider time) : IEmailConfirmationService
    {
        private const string InvalidLink = "This confirmation link is not valid or has expired.";

        public async Task<bool> IssueAsync(Guid userId, string email, CancellationToken cancellationToken)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
            var (subject, body) = EmailTemplates.Confirmation(options.Value.WebBaseUrl, token);
            if (!await outbox.EnqueueAsync(email, EmailKind.EmailConfirmation, subject, body, cancellationToken))
            {
                return false;
            }

            await context.EmailConfirmations
                .Where(c => c.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken);
            context.EmailConfirmations.Add(new EmailConfirmation
            {
                UserId = userId,
                TokenHash = Hash(token),
                ExpiresAt = time.GetUtcNow() + EmailLimits.ConfirmationLinkLifetime
            });
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }

        // Both methods below lock the user's row before anything else. In a different order a confirmation and
        // a resend arriving together would each wait for what the other holds.
        private Task LockUserAsync(Guid userId, CancellationToken cancellationToken) =>
            context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Users" WHERE "Id" = {userId} FOR NO KEY UPDATE""", cancellationToken);

        public async Task<Result> ResendAsync(Guid userId, CancellationToken cancellationToken)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            // Also one resend of an account at a time: there is a single row per account to replace.
            await LockUserAsync(userId, cancellationToken);

            var user = await context.Users
                .Where(u => u.Id == userId)
                .Select(u => new { u.Email, u.EmailConfirmed })
                .FirstOrDefaultAsync(cancellationToken);
            if (user is null)
            {
                return Result.Failure(ErrorType.NotFound, "There is no such account.");
            }

            if (user.EmailConfirmed)
            {
                return Result.Success();
            }

            if (!await IssueAsync(userId, user.Email!, cancellationToken))
            {
                return Result.Failure(
                    ErrorType.Conflict, "Too many emails were sent to this address. Try again tomorrow.");
            }

            await transaction.CommitAsync(cancellationToken);
            return Result.Success();
        }

        public async Task<Result> ConfirmAsync(Guid userId, string token, CancellationToken cancellationToken)
        {
            var hash = Hash(token);
            var now = time.GetUtcNow();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await LockUserAsync(userId, cancellationToken);
            // Deleting is what takes the token, so it works once even if two requests arrive together.
            int taken = await context.EmailConfirmations
                .Where(c => c.UserId == userId && c.TokenHash == hash && c.ExpiresAt > now)
                .ExecuteDeleteAsync(cancellationToken);
            if (taken == 1)
            {
                await context.Users
                    .Where(u => u.Id == userId)
                    .ExecuteUpdateAsync(set => set.SetProperty(u => u.EmailConfirmed, true), cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return Result.Success();
            }

            // Following the link again after it worked is not an error.
            return await context.IsEmailConfirmedAsync(userId, cancellationToken)
                ? Result.Success()
                : Result.Failure(ErrorType.Validation, InvalidLink);
        }

        private static string Hash(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
