namespace booking.Services.Payments
{
    // Stands in for a real provider in development and tests: no money moves.
    public class FakePaymentGateway : IPaymentGateway
    {
        public string Name => "fake";

        public Task<ProviderIntent> CreateIntentAsync(
            decimal amount, string currency, string idempotencyKey, CancellationToken cancellationToken)
        {
            var paymentId = $"fake_{idempotencyKey}";
            return Task.FromResult(new ProviderIntent(paymentId, $"https://pay.example.test/{paymentId}"));
        }
    }
}
