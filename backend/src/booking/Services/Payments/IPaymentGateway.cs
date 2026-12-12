namespace booking.Services.Payments
{
    public sealed record ProviderIntent(string PaymentId, string CheckoutUrl);

    // Everything provider-specific stays behind this interface.
    public interface IPaymentGateway
    {
        string Name { get; }

        // The same idempotency key must give the same payment, however often it is sent.
        Task<ProviderIntent> CreateIntentAsync(
            decimal amount, string currency, string idempotencyKey, CancellationToken cancellationToken);
    }
}
