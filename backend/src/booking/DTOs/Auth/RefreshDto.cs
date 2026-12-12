using System.ComponentModel.DataAnnotations;

namespace booking.DTOs.Auth
{
    public class RefreshDto
    {
        [Required(ErrorMessage = "RefreshToken is required.")]
        [StringLength(200, ErrorMessage = "RefreshToken cannot exceed {1} characters.")]
        public required string RefreshToken { get; set; }
    }
}
