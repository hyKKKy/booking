using System.Text.Json.Serialization;
using booking.Entities.Enums;

namespace booking.DTOs.Bookings
{
    public class BookingDto
    {
        public Guid Id { get; set; }
        public Guid RoomTypeId { get; set; }
        // Assigned at check-in.
        public Guid? RoomId { get; set; }
        public DateOnly CheckIn { get; set; }
        public DateOnly CheckOut { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<Status>))]
        public Status Status { get; set; }

        public decimal TotalPrice { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        // While pending: the moment the room is released unless the booking is confirmed.
        public DateTimeOffset? HoldExpiresAt { get; set; }
    }
}
