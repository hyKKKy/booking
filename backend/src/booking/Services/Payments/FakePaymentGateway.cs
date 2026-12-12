using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace booking.Services.Payments
{
    // Stands in for a real provider in development and tests: no money moves.
    // Its webhooks are signed the way real providers sign them: HMAC of "timestamp.body".
    public class FakePaymentGateway : IPaymentGateway
    {
        public const string ProviderName = "fake";

        // How old a signed request may be, so a captured one cannot be replayed later.
        private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);

        private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

        private readonly TimeProvider _timeProvider;
        private readonly byte[] _secret;

        public FakePaymentGateway(TimeProvider timeProvider, IOptions<PaymentOptions> options)
        {
            _timeProvider = timeProvider;
            _secret = options.Value.WebhookSecret is { } secret
                ? Encoding.UTF8.GetBytes(secret)
                : RandomNumberGenerator.GetBytes(32);
        }

        public string Name => ProviderName;

        public Task<ProviderIntent> CreateIntentAsync(
            decimal amount, string currency, string idempotencyKey, CancellationToken cancellationToken)
        {
            var paymentId = $"fake_{idempotencyKey}";
            return Task.FromResult(new ProviderIntent(paymentId, $"https://pay.example.test/{paymentId}"));
        }

        public Task RefundAsync(
            string paymentId, decimal amount, string currency, string idempotencyKey,
            CancellationToken cancellationToken) => Task.CompletedTask;

        public ProviderEvent? ParseWebhook(byte[] body, string? signature)
        {
            var parts = signature?.Split(',');
            if (parts is not [['t', '=', .. var time], ['v', '1', '=', .. var mac]]
                || !long.TryParse(time, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
                || Math.Abs(_timeProvider.GetUtcNow().ToUnixTimeSeconds() - seconds) > Tolerance.TotalSeconds)
            {
                return null;
            }

            var expected = Encoding.ASCII.GetBytes(Mac(body, time));
            if (!CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(mac)))
            {
                return null;
            }

            try
            {
                var parsed = JsonSerializer.Deserialize<ProviderEvent>(body, Json);
                return parsed is { Id.Length: > 0 and <= 100, Type: not null, PaymentId: not null, Currency: not null }
                    ? parsed
                    : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        // What the provider would send. Used by tests and by the development-only endpoint.
        public (byte[] Body, string Signature) Sign(ProviderEvent providerEvent)
        {
            var body = JsonSerializer.SerializeToUtf8Bytes(providerEvent, Json);
            var time = _timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
            return (body, $"t={time},v1={Mac(body, time)}");
        }

        private string Mac(byte[] body, string time)
        {
            byte[] signed = [.. Encoding.ASCII.GetBytes(time + "."), .. body];
            return Convert.ToHexStringLower(HMACSHA256.HashData(_secret, signed));
        }
    }
}
