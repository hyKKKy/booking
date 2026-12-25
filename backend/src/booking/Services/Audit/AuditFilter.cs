namespace booking.Services.Audit
{
    public record AuditFilter(
        Guid? HotelId = null,
        Guid? ActorUserId = null,
        string? Action = null,
        DateTimeOffset? From = null,
        DateTimeOffset? To = null);
}
