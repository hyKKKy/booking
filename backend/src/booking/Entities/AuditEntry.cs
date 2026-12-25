namespace booking.Entities
{
    // One thing a person (or the system) did that changed something others rely on. Rows are only ever added.
    // There is no foreign key to the user or the hotel: the record has to outlive both.
    public class AuditEntry
    {
        public Guid Id { get; set; }
        public DateTimeOffset At { get; set; }

        // Null when the system acted on its own.
        public Guid? ActorUserId { get; set; }

        // One of AuditActions, such as "booking.cancelled".
        public required string Action { get; set; }
        public required string TargetType { get; set; }
        public Guid TargetId { get; set; }

        // The hotel the action concerns, so that its owners can read their own trail. Null for account events.
        public Guid? HotelId { get; set; }

        // Short and free of personal data: field names and status changes, never values typed by users.
        public string? Details { get; set; }
    }
}
