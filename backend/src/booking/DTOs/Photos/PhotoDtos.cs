using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using booking.Common;
using booking.Entities.Enums;

namespace booking.DTOs.Photos
{
    public class HotelPhotoDto
    {
        public Guid Id { get; set; }
        public Guid HotelId { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<PhotoStatus>))]
        public PhotoStatus Status { get; set; }

        public int Width { get; set; }
        public int Height { get; set; }
    }

    // For the moderation queue, which is not looking at one hotel.
    public class ModerationPhotoDto : HotelPhotoDto
    {
        public required string HotelName { get; set; }
        public required string City { get; set; }
    }

    public class ReorderPhotosDto
    {
        // Every photo of the hotel, in the new order.
        [Required, MaxLength(PhotoLimits.PerHotelMax)]
        public required List<Guid> PhotoIds { get; set; }
    }
}
