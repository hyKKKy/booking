namespace booking.DTOs.Search
{
    public class RoomTypeSearchResultDto
    {
        public Guid RoomTypeId { get; set; }
        public required string RoomTypeName { get; set; }
        public int Capacity { get; set; }
        public string? Description { get; set; }
        public Guid HotelId { get; set; }
        public required string HotelName { get; set; }
        public required string City { get; set; }
        public required string Address { get; set; }
        // The hotel's first approved photo, if it has one.
        public Guid? CoverPhotoId { get; set; }

        // Of the hotel, from reviews that are not hidden. No average while there are none.
        public int ReviewCount { get; set; }
        public decimal? AverageRating { get; set; }

        // How many rooms of this type are free on every night of the stay.
        public int AvailableRooms { get; set; }

        public decimal TotalPrice { get; set; }
        public required IReadOnlyList<NightPriceDto> Nights { get; set; }
    }

    public class NightPriceDto
    {
        public DateOnly Date { get; set; }
        public decimal Price { get; set; }
    }
}
