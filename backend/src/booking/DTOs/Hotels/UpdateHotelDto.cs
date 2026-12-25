using System.ComponentModel.DataAnnotations;
using booking.Common;
using booking.Infrastructure;

namespace booking.DTOs.Hotels
{
    public class UpdateHotelDto
    {
        [Required(ErrorMessage = "Name is required.")]
        [StringLength(HotelLimits.NameMax, ErrorMessage = "Name cannot exceed {1} characters.")]
        [MinLength(HotelLimits.NameMin, ErrorMessage = "Name must be at least {1} characters long.")]
        public required string Name { get; set; }

        [Required(ErrorMessage = "Address is required.")]
        [StringLength(HotelLimits.AddressMax, ErrorMessage = "Address cannot exceed {1} characters.")]
        [MinLength(HotelLimits.AddressMin, ErrorMessage = "Address must be at least {1} characters long.")]
        public required string Address { get; set; }

        [Required(ErrorMessage = "City is required.")]
        [StringLength(HotelLimits.CityMax, ErrorMessage = "City cannot exceed {1} characters.")]
        [MinLength(HotelLimits.CityMin, ErrorMessage = "City must be at least {1} characters long.")]
        public required string City { get; set; }

        [StringLength(HotelLimits.DescriptionMax, ErrorMessage = "Description cannot exceed {1} characters.")]
        public string? Description { get; set; }

        // Optional. A new hotel without one uses UTC; an update without one keeps the current zone.
        [StringLength(HotelLimits.TimeZoneMax, ErrorMessage = "Time zone cannot exceed {1} characters.")]
        [TimeZoneId]
        public string? TimeZoneId { get; set; }
    }
}
