using booking.Entities.Enums;

namespace booking.Entities
{
    // The payment of a booking; a declined card is retried on the same payment.
    // No card data is stored: the provider's page collects it.
    public class Payment
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public Booking Booking { get; set; } = null!;
        public required string Provider { get; set; }
        public required string ProviderPaymentId { get; set; }
        public required string CheckoutUrl { get; set; }
        public decimal Amount { get; set; }
        public required string Currency { get; set; }
        public PaymentStatus Status { get; set; } = PaymentStatus.RequiresAction;
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? RefundAttemptedAt { get; set; }
        public uint RowVersion { get; set; }
    }
}
