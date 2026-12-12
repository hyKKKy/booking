namespace booking.Entities
{
    // How many rooms of a type exist and how many are taken on one night.
    // The database refuses Booked + Held > Total, so a night cannot be oversold even by a bug.
    public class InventoryDay
    {
        public Guid RoomTypeId { get; set; }
        public RoomType RoomType { get; set; } = null!;
        public DateOnly Date { get; set; }
        public int Total { get; set; }
        public int Booked { get; set; } // confirmed and checked-in stays
        public int Held { get; set; }   // pending bookings waiting for confirmation
    }
}
