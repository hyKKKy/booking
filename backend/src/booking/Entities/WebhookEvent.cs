namespace booking.Entities
{
    // Events already processed. Providers deliver at least once; the key makes the effect happen once.
    public class WebhookEvent
    {
        public required string Provider { get; set; }
        public required string EventId { get; set; }
        public DateTimeOffset ReceivedAt { get; set; }
    }
}
