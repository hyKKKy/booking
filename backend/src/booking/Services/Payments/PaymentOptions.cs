using System.ComponentModel.DataAnnotations;

namespace booking.Services.Payments
{
    // Configuration section "Payments".
    public class PaymentOptions
    {
        public const string SectionName = "Payments";

        // Prices have no currency of their own yet: the whole platform uses one.
        [Required, StringLength(3, MinimumLength = 3)]
        public string Currency { get; set; } = "UAH";

        // Secret that signs the provider's webhooks. Without one a random secret is made at startup,
        // so no request from outside can pass as the provider.
        [MinLength(32)]
        public string? WebhookSecret { get; set; }

        // The fake provider takes no money, so in Production it has to be asked for (a public demo).
        public bool AllowFakeProvider { get; set; }

        public bool RefundInBackground { get; set; } = true;

        [Range(1, 3600)]
        public int RefundSweepSeconds { get; set; } = 30;
    }
}
