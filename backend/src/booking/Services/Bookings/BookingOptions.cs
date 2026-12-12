using System.ComponentModel.DataAnnotations;

namespace booking.Services.Bookings
{
    // Configuration section "Bookings".
    public class BookingOptions
    {
        public const string SectionName = "Bookings";

        // How long a pending booking keeps its room while the guest pays.
        [Range(1, 43_200)]
        public int HoldMinutes { get; set; } = 15;

        public bool ExpireHoldsInBackground { get; set; } = true;

        [Range(1, 3_600)]
        public int ExpirySweepSeconds { get; set; } = 30;
    }
}
