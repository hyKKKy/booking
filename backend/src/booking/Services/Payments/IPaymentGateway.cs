namespace booking.Services.Payments
{
    public sealed record ProviderIntent(string PaymentId, string CheckoutUrl);

    public sealed record ProviderEvent(string Id, string Type, string PaymentId, decimal Amount, string Currency)
    {
        public const string Succeeded = "payment.succeeded";
    }

    // Everything provider-specific stays behind this interface.
    public interface IPaymentGateway
    {
        string Name { get; }

        // The same idempotency key must give the same payment, however often it is sent.
        Task<ProviderIntent> CreateIntentAsync(
            decimal amount, string currency, string idempotencyKey, CancellationToken cancellationToken);

        // Returns all the money of a payment. The same idempotency key must refund only once.
        Task RefundAsync(
            string paymentId, decimal amount, string currency, string idempotencyKey, CancellationToken cancellationToken);

        // Null when the body was not signed by the provider recently or cannot be read.
        ProviderEvent? ParseWebhook(byte[] body, string? signature);
    }
}
