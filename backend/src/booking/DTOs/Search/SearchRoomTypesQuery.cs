using System.ComponentModel.DataAnnotations;

namespace booking.DTOs.Search
{
    public class SearchRoomTypesQuery
    {
        [Required(ErrorMessage = "City is required.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "City must be between 2 and 100 characters.")]
        public required string City { get; set; }

        public required DateOnly CheckIn { get; set; }

        public required DateOnly CheckOut { get; set; }

        [Range(1, 10, ErrorMessage = "Guests must be between 1 and 10.")]
        public required int Guests { get; set; }
    }
}
