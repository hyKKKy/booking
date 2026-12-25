using booking.Common;

namespace booking.Services.Audit
{
    public interface IAuditLog
    {
        // Adds the record to the current unit of work: it is saved by the caller's next SaveChanges, in the same
        // transaction as the change it describes. Nothing is written until then.
        void Record(
            Guid? actorUserId,
            string action,
            string targetType,
            Guid targetId,
            Guid? hotelId = null,
            string? details = null);

        Task<PagedResult<AuditEntryDto>> GetAsync(AuditFilter filter, PageQuery paging, CancellationToken cancellationToken);
    }
}
