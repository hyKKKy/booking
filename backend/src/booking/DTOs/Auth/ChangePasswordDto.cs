using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using booking.Common;
using booking.Infrastructure;
using booking.Services.Auth;

namespace booking.DTOs.Auth
{
    public class ChangePasswordDto : IValidatableObject
    {
        [JsonConverter(typeof(RawStringConverter))]
        [Required(ErrorMessage = "Current password is required.")]
        [StringLength(UserLimits.LoginPasswordMaxChars, ErrorMessage = "Password cannot exceed {1} characters.")]
        public required string CurrentPassword { get; set; }

        [JsonConverter(typeof(RawStringConverter))]
        [Required(ErrorMessage = "New password is required.")]
        public required string NewPassword { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            foreach (var error in PasswordRules.Validate(NewPassword, nameof(NewPassword)))
            {
                yield return error;
            }

            if (NewPassword != null && NewPassword == CurrentPassword)
            {
                yield return new ValidationResult(
                    "The new password must differ from the current one.", [nameof(NewPassword)]);
            }
        }
    }
}
