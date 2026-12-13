using System.ComponentModel.DataAnnotations;
using booking.Common;

namespace booking.DTOs.Auth
{
    // In the body rather than the address, so that it does not end up in request logs.
    public class ConfirmEmailDto
    {
        [Required(ErrorMessage = "Token is required.")]
        [StringLength(UserLimits.ConfirmationTokenMax, ErrorMessage = "Token cannot exceed {1} characters.")]
        public required string Token { get; set; }
    }
}
