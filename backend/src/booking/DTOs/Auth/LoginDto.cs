using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using booking.Common;
using booking.Infrastructure;

namespace booking.DTOs.Auth
{
    public class LoginDto
    {
        [Required(ErrorMessage = "Email is required.")]
        [StringLength(UserLimits.EmailMax, ErrorMessage = "Email cannot exceed {1} characters.")]
        public required string Email { get; set; }

        [JsonConverter(typeof(RawStringConverter))]
        [Required(ErrorMessage = "Password is required.")]
        [StringLength(UserLimits.LoginPasswordMaxChars, ErrorMessage = "Password cannot exceed {1} characters.")]
        public required string Password { get; set; }
    }
}
