using booking.Common;
using booking.Data;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace booking.Services.Properties
{
    // What the member and invitation services share: who may change a team, and one change at a time.
    internal static class TeamGuard
    {
        public static async Task<Result> CheckOwnerAsync(
            this AppDbContext context, Guid hotelId, Actor actor, CancellationToken cancellationToken)
        {
            var role = await context.HotelMembers
                .Where(m => m.HotelId == hotelId && m.UserId == actor.UserId)
                .Select(m => (MemberRole?)m.Role)
                .FirstOrDefaultAsync(cancellationToken);

            // Strangers cannot tell an existing hotel from a missing one.
            bool exists = await context.Hotels.AnyAsync(h => h.Id == hotelId, cancellationToken);
            if (!exists || (!actor.IsAdmin && role == null))
            {
                return Result.Failure(ErrorType.NotFound, $"Hotel with ID {hotelId} not found.");
            }

            if (!actor.IsAdmin && role != MemberRole.Owner)
            {
                return Result.Failure(ErrorType.Forbidden, "Only an owner of the hotel can manage its team.");
            }

            return Result.Success();
        }

        // Without this, two owners removing each other at the same moment would both see a second
        // owner and leave none, and one invitation could be accepted twice.
        public static async Task<IDbContextTransaction> LockTeamAsync(
            this AppDbContext context, Guid hotelId, CancellationToken cancellationToken)
        {
            var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
            await context.Database.ExecuteSqlAsync(
                $"""SELECT 1 FROM "Hotels" WHERE "Id" = {hotelId} FOR NO KEY UPDATE""", cancellationToken);
            return transaction;
        }
    }
}
