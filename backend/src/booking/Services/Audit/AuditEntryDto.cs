namespace booking.Services.Audit
{
    public class AuditEntryDto
    {
        public required Guid Id { get; set; }
        public required DateTimeOffset At { get; set; }
        public Guid? ActorUserId { get; set; }

        // Null for the system, or when the account has been deleted since. A hotel's owners also get null
        // (and no user id) for people outside the hotel's team.
        public string? ActorName { get; set; }
        public required string Action { get; set; }
        public required string TargetType { get; set; }
        public required Guid TargetId { get; set; }
        public Guid? HotelId { get; set; }
        public string? Details { get; set; }
    }
}
