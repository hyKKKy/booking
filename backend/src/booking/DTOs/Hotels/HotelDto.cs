using System.Text.Json.Serialization;
using booking.Entities.Enums;

namespace booking.DTOs.Hotels
{
    public class HotelDto
    {
        public Guid Id { get; set; }
        public required string Name { get; set; }
        public required string Address { get; set; }
        public required string City { get; set; }
        public string? Description { get; set; }
        public string TimeZoneId { get; set; } = "UTC";

        [JsonConverter(typeof(JsonStringEnumConverter<HotelStatus>))]
        public HotelStatus Status { get; set; }
    }
}
