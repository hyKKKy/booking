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

        public async Task<PagedResult<AuditEntryDto>> GetAsync(
            AuditFilter filter, PageQuery paging, CancellationToken cancellationToken)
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

            if (filter.From is { } from)
            {
                query = query.Where(e => e.At >= from);
            }

            if (filter.To is { } to)
            {
                query = query.Where(e => e.At < to);
            }

            return await query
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
}
