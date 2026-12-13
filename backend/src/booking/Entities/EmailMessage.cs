using booking.Entities.Enums;

namespace booking.Entities
{
    // An email waiting to be sent, and afterwards the record that it was. Written in the same transaction
    // as the change that causes it, so neither exists without the other.
    public class EmailMessage
    {
        public Guid Id { get; set; }

        // Lower case, as accounts store it.
        public required string Recipient { get; set; }
        public EmailKind Kind { get; set; }
        public required string Subject { get; set; }

        // Holds a one-time link, so it is erased once the message is sent or given up.
        public string? Body { get; set; }

        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset NextAttemptAt { get; set; }
        public int Attempts { get; set; }
        public DateTimeOffset? SentAt { get; set; }
        public DateTimeOffset? FailedAt { get; set; }
    }
}
