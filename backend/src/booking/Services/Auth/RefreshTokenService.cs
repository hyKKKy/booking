using System.Security.Cryptography;
using System.Text;
using booking.Data;
using booking.Entities;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Auth
{
    // Every change to a user's tokens runs in a transaction that first locks the user row, so that a
    // rotation and a revocation of the same user cannot interleave and leave a live token behind.
    public class RefreshTokenService(
        AppDbContext context,
        TimeProvider timeProvider,
        ILogger<RefreshTokenService> logger) : IRefreshTokenService
    {
        public async Task<string?> IssueAsync(User user, CancellationToken cancellationToken)
        {
            var userId = user.Id;
            var now = timeProvider.GetUtcNow();
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await LockUserAsync(userId, cancellationToken);

            // A password reset or change renews the stamp. One that finished while this login was checking
            // the old password must not be followed by a new session.
            var stamp = await context.Users
                .Where(u => u.Id == userId)
                .Select(u => u.SecurityStamp)
                .SingleOrDefaultAsync(cancellationToken);
            if (stamp != user.SecurityStamp)
            {
                return null;
            }

            // Old rows of this user are of no use any more; this keeps the table small.
            await context.RefreshTokens
                .Where(t => t.UserId == userId && t.ExpiresAt <= now)
                .ExecuteDeleteAsync(cancellationToken);

            var token = Add(userId, Guid.NewGuid(), now, now + AuthLimits.MaxSessionLifetime);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return token;
        }

        public async Task<RotationResult?> RotateAsync(string refreshToken, CancellationToken cancellationToken)
        {
            var hash = HashToken(refreshToken);
            var userId = await FindOwnerAsync(hash, cancellationToken);
            if (userId is null)
            {
                return null;
            }

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await LockUserAsync(userId.Value, cancellationToken);

            // Read after the lock: another request may have used or revoked the token meanwhile.
            var current = await context.RefreshTokens
                .AsNoTracking()
                .SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
            var now = timeProvider.GetUtcNow();
            if (current is null || current.ExpiresAt <= now)
            {
                return null;
            }

            if (current.RevokedAt is not null)
            {
                logger.LogWarning("Revoked refresh token presented for user {UserId}", current.UserId);
                return null;
            }

            if (current.UsedAt is not null)
            {
                // Someone presents a token that was already exchanged: either the client or a thief holds
                // a copy. We cannot tell which, so the whole login ends.
                logger.LogWarning("Refresh token reuse for user {UserId}; revoking the family", current.UserId);
                await RevokeFamilyAsync(current.FamilyId, now, cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return null;
            }

            var user = await context.Users.SingleOrDefaultAsync(u => u.Id == current.UserId, cancellationToken);
            if (user is null)
            {
                return null;
            }

            await context.RefreshTokens
                .Where(t => t.Id == current.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.UsedAt, now), cancellationToken);
            var next = Add(current.UserId, current.FamilyId, now, current.FamilyExpiresAt);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new RotationResult(user, next);
        }

        public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken)
        {
            var hash = HashToken(refreshToken);
            var found = await context.RefreshTokens
                .AsNoTracking()
                .Where(t => t.TokenHash == hash)
                .Select(t => new { t.UserId, t.FamilyId })
                .SingleOrDefaultAsync(cancellationToken);
            if (found is null)
            {
                return;
            }

            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await LockUserAsync(found.UserId, cancellationToken);
            await RevokeFamilyAsync(found.FamilyId, timeProvider.GetUtcNow(), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        public async Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken)
        {
            await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await LockUserAsync(userId, cancellationToken);
            var now = timeProvider.GetUtcNow();
            await context.RefreshTokens
                .Where(t => t.UserId == userId && t.RevokedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        private Task<Guid?> FindOwnerAsync(string hash, CancellationToken cancellationToken) =>
            context.RefreshTokens
                .Where(t => t.TokenHash == hash)
                .Select(t => (Guid?)t.UserId)
                .SingleOrDefaultAsync(cancellationToken);

        // NO KEY UPDATE does not block inserts that only reference the user, such as new bookings.
        private Task LockUserAsync(Guid userId, CancellationToken cancellationToken) =>
            context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Users" WHERE "Id" = {userId} FOR NO KEY UPDATE""", cancellationToken);

        private Task RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken cancellationToken) =>
            context.RefreshTokens
                .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now), cancellationToken);

        private string Add(Guid userId, Guid familyId, DateTimeOffset now, DateTimeOffset familyExpiresAt)
        {
            var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
            context.RefreshTokens.Add(new RefreshToken
            {
                UserId = userId,
                FamilyId = familyId,
                TokenHash = HashToken(token),
                CreatedAt = now,
                ExpiresAt = now + AuthLimits.RefreshTokenLifetime < familyExpiresAt
                    ? now + AuthLimits.RefreshTokenLifetime
                    : familyExpiresAt,
                FamilyExpiresAt = familyExpiresAt
            });
            return token;
        }

        // The token is 256 random bits, so a fast hash is enough: there is nothing to guess.
        private static string HashToken(string token) =>
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }
}
