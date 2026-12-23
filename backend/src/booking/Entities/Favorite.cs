namespace booking.Entities
{
    // A hotel a guest saved for later. Key: (UserId, HotelId), so a hotel is saved once.
    public class Favorite
    {
        public Guid UserId { get; set; }
        public Guid HotelId { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
    }
}
