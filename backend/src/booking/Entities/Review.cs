namespace booking.Entities
{
    // A guest's opinion of a stay. One per booking, and only after the guest has checked out.
    public class Review
    {
        public Guid Id { get; set; }
        public Guid BookingId { get; set; }
        public Guid HotelId { get; set; }
        public Guid UserId { get; set; }
        public int Rating { get; set; }
        public string? Comment { get; set; }
        public DateTimeOffset CreatedAt { get; set; }

        // An admin took it down. Kept, so it can be restored and the trail stays whole.
        public bool Hidden { get; set; }
    }
}
