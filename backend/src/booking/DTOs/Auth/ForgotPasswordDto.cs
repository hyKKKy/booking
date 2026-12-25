using System.ComponentModel.DataAnnotations;
using booking.Common;

namespace booking.DTOs.Auth
{
    public class ForgotPasswordDto
    {
        [Required(ErrorMessage = "Email is required.")]
        [StringLength(UserLimits.EmailMax, ErrorMessage = "Email cannot exceed {1} characters.")]
        public required string Email { get; set; }
    }
}
