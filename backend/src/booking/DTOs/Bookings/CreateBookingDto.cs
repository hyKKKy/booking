namespace booking.DTOs.Bookings
{
    // The user, price and status are decided by the server and are deliberately absent here.
    public class CreateBookingDto
    {
        public required Guid RoomTypeId { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }

        // The total the guest was shown. When given and the price has changed since, no booking is made.
        // It is only compared: the price stored is always the one the server calculates.
        public decimal? ExpectedTotal { get; set; }
    }
}
