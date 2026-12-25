using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using booking.Common;
using booking.Infrastructure;
using booking.Services.Auth;

namespace booking.DTOs.Auth
{
    // The token is in the body rather than the address, so that it does not end up in request logs.
    public class ResetPasswordDto : IValidatableObject
    {
        [Required(ErrorMessage = "Token is required.")]
        [StringLength(UserLimits.ConfirmationTokenMax, ErrorMessage = "Token cannot exceed {1} characters.")]
        public required string Token { get; set; }

        [JsonConverter(typeof(RawStringConverter))]
        [Required(ErrorMessage = "Password is required.")]
        public required string NewPassword { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            PasswordRules.Validate(NewPassword, nameof(NewPassword));
    }
}
