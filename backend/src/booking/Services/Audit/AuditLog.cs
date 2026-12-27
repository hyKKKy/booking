using booking.Common;
using booking.Data;
using booking.Entities;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Audit
{
    public class AuditLog(AppDbContext context, TimeProvider time) : IAuditLog
    {
        public void Record(
            Guid? actorUserId, string action, string targetType, Guid targetId, Guid? hotelId = null, string? details = null) =>
            context.AuditEntries.Add(new AuditEntry
            {
                Id = Guid.NewGuid(),
                At = time.GetUtcNow(),
                ActorUserId = actorUserId,
                Action = action,
                TargetType = targetType,
                TargetId = targetId,
                HotelId = hotelId,
                Details = details
            });

        public Task<PagedResult<AuditEntryDto>> GetAsync(
            AuditFilter filter, PageQuery paging, CancellationToken cancellationToken) =>
            ReadAsync(Filter(filter), paging, cancellationToken);

        public async Task<PagedResult<AuditEntryDto>> GetForHotelAsync(
            Guid hotelId, AuditFilter filter, PageQuery paging, CancellationToken cancellationToken)
        {
            // Members, and those who were removed since. Everyone else who appears in the trail is a guest or
            // the platform's staff, and the hotel must not learn who they are from it.
            var team = context.HotelMembers
                .Where(m => m.HotelId == hotelId)
                .Select(m => m.UserId)
                .Concat(context.AuditEntries
                    .Where(a => a.HotelId == hotelId && a.Action == AuditActions.MemberRemoved)
                    .Select(a => a.TargetId));

            // The route decides the hotel, whatever the query string says.
            var query = Filter(filter with { HotelId = hotelId });
            if (filter.ActorUserId is not null)
            {
                // Otherwise filtering by a guest's id would pick out their entries again.
                query = query.Where(e => team.Any(id => id == e.ActorUserId));
            }

            var page = await ReadAsync(query, paging, cancellationToken);
            var actorIds = page.Items.Where(e => e.ActorUserId != null).Select(e => e.ActorUserId!.Value).Distinct().ToList();
            var named = await team.Where(id => actorIds.Contains(id)).Distinct().ToListAsync(cancellationToken);
            foreach (var entry in page.Items.Where(e => e.ActorUserId is { } id && !named.Contains(id)))
            {
                entry.ActorUserId = null;
                entry.ActorName = null;
            }

            return page;
        }

        private IQueryable<AuditEntry> Filter(AuditFilter filter)
        {
            var query = context.AuditEntries.AsNoTracking();
            if (filter.HotelId is { } hotelId)
            {
                query = query.Where(e => e.HotelId == hotelId);
            }

            if (filter.ActorUserId is { } actorId)
            {
                query = query.Where(e => e.ActorUserId == actorId);
            }

            if (!string.IsNullOrEmpty(filter.Action))
            {
                query = query.Where(e => e.Action == filter.Action);
            }

            // The database only takes times in UTC, so another offset is converted rather than failing.
            if (filter.From is { } from)
            {
                var fromUtc = from.ToUniversalTime();
                query = query.Where(e => e.At >= fromUtc);
            }

            if (filter.To is { } to)
            {
                var toUtc = to.ToUniversalTime();
                query = query.Where(e => e.At < toUtc);
            }

            return query;
        }

        private Task<PagedResult<AuditEntryDto>> ReadAsync(
            IQueryable<AuditEntry> query, PageQuery paging, CancellationToken cancellationToken) =>
            query
                .OrderByDescending(e => e.At)
                .ThenByDescending(e => e.Id)
                .Select(e => new AuditEntryDto
                {
                    Id = e.Id,
                    At = e.At,
                    ActorUserId = e.ActorUserId,
                    ActorName = context.Users.Where(u => u.Id == e.ActorUserId).Select(u => u.Name).FirstOrDefault(),
                    Action = e.Action,
                    TargetType = e.TargetType,
                    TargetId = e.TargetId,
                    HotelId = e.HotelId,
                    Details = e.Details
                })
                .ToPagedAsync(paging, cancellationToken);
    }
}
