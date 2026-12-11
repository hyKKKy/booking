namespace booking.DTOs.Bookings
{
    // The user, price and status are decided by the server and are deliberately absent here.
    public class CreateBookingDto
    {
        public required Guid RoomTypeId { get; set; }
        public required DateOnly CheckIn { get; set; }
        public required DateOnly CheckOut { get; set; }
    }
}
