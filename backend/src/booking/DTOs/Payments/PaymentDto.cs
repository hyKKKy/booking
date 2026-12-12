using System.Text.Json.Serialization;
using booking.Entities.Enums;

namespace booking.DTOs.Payments
{
    public class PaymentDto
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public decimal Amount { get; set; }
        public required string Currency { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<PaymentStatus>))]
        public PaymentStatus Status { get; set; }

        // Where the guest enters their payment details. Only shown to the guest.
        public string? CheckoutUrl { get; set; }
    }
}
