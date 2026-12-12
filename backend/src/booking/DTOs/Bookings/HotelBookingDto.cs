namespace booking.DTOs.Bookings
{
    // A booking as the hotel sees it. Guest contact data is filled in only while the booking is
    // active: the hotel does not need it for cancelled or finished stays.
    public class HotelBookingDto : BookingDto
    {
        public string? GuestName { get; set; }
        public string? GuestEmail { get; set; }
    }
}
