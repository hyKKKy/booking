using System.ComponentModel.DataAnnotations;
using booking.Common;

namespace booking.DTOs.Prices
{
    // Dates form the half-open range [From, To), like a stay: To itself is not included.
    public class DateRangeDto
    {
        [Required(ErrorMessage = "From is required.")]
        public DateOnly? From { get; set; }

        [Required(ErrorMessage = "To is required.")]
        public DateOnly? To { get; set; }
    }

    public class SetPricesDto : DateRangeDto
    {
        [Range(typeof(decimal), RoomTypeLimits.BasePriceMin, RoomTypeLimits.BasePriceMax,
            ParseLimitsInInvariantCulture = true,
            ConvertValueInInvariantCulture = true,
            ErrorMessage = "Price must be between {1} and {2}.")]
        public decimal Price { get; set; }
    }

    public class NightlyPriceDto
    {
        public DateOnly Date { get; set; }
        public decimal Price { get; set; }
    }
}
