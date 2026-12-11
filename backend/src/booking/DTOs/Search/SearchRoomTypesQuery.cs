using System.ComponentModel.DataAnnotations;
using booking.Common;

namespace booking.DTOs.Search
{
    public class SearchRoomTypesQuery
    {
        [Required(ErrorMessage = "City is required.")]
        [StringLength(HotelLimits.CityMax, MinimumLength = HotelLimits.CityMin, ErrorMessage = "City must be between {2} and {1} characters.")]
        public required string City { get; set; }

        public required DateOnly CheckIn { get; set; }

        public required DateOnly CheckOut { get; set; }

        [Range(RoomTypeLimits.CapacityMin, RoomTypeLimits.CapacityMax, ErrorMessage = "Guests must be between {1} and {2}.")]
        public required int Guests { get; set; }
    }
}
