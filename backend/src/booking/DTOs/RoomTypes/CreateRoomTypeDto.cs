using System.ComponentModel.DataAnnotations;
using booking.Common;

namespace booking.DTOs.RoomTypes
{
    public class CreateRoomTypeDto
    {
        [Required(ErrorMessage = "Name is required.")]
        [StringLength(RoomTypeLimits.NameMax, ErrorMessage = "Name cannot exceed {1} characters.")]
        [MinLength(RoomTypeLimits.NameMin, ErrorMessage = "Name must be at least {1} characters long.")]
        public required string Name { get; set; }

        [Range(RoomTypeLimits.CapacityMin, RoomTypeLimits.CapacityMax, ErrorMessage = "Capacity must be between {1} and {2}.")]
        public int Capacity { get; set; }

        [Range(typeof(decimal), RoomTypeLimits.BasePriceMin, RoomTypeLimits.BasePriceMax,
            ParseLimitsInInvariantCulture = true,
            ConvertValueInInvariantCulture = true,
            ErrorMessage = "BasePrice must be between {1} and {2}.")]
        public decimal BasePrice { get; set; }

        [StringLength(RoomTypeLimits.DescriptionMax, ErrorMessage = "Description cannot exceed {1} characters.")]
        public string? Description { get; set; }
        public required Guid HotelId { get; set; }
    }
}
