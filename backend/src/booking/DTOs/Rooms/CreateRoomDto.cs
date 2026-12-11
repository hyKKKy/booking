using System.ComponentModel.DataAnnotations;
using booking.Common;

namespace booking.DTOs.Rooms
{
    public class CreateRoomDto
    {
        [Required(ErrorMessage = "Number is required.")]
        [StringLength(RoomLimits.NumberMax, ErrorMessage = "Number cannot exceed {1} characters.")]
        public required string Number { get; set; }

        public required Guid RoomTypeId { get; set; }
    }
}
