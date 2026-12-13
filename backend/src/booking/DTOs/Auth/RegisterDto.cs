using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json.Serialization;
using booking.Common;
using booking.Infrastructure;
using booking.Services.Auth;

namespace booking.DTOs.Auth
{
    public class RegisterDto : IValidatableObject
    {
        [Required(ErrorMessage = "Name is required.")]
        [StringLength(UserLimits.NameMax, ErrorMessage = "Name cannot exceed {1} characters.")]
        [MinLength(UserLimits.NameMin, ErrorMessage = "Name must be at least {1} characters long.")]
        public required string Name { get; set; }

        [Required(ErrorMessage = "Email is required.")]
        [StringLength(UserLimits.EmailMax, ErrorMessage = "Email cannot exceed {1} characters.")]
        [EmailAddress(ErrorMessage = "Email is not valid.")]
        [BareEmailAddress(ErrorMessage = "Email is not valid.")]
        public required string Email { get; set; }

        [JsonConverter(typeof(RawStringConverter))]
        [Required(ErrorMessage = "Password is required.")]
        public required string Password { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (Password != null
                && new System.Globalization.StringInfo(Password).LengthInTextElements < UserLimits.PasswordMin)
            {
                yield return new ValidationResult(
                    $"Password must be at least {UserLimits.PasswordMin} characters long.",
                    [nameof(Password)]);
            }

            if (Password != null && Encoding.UTF8.GetByteCount(Password) > UserLimits.PasswordMaxBytes)
            {
                yield return new ValidationResult(
                    $"Password cannot be longer than {UserLimits.PasswordMaxBytes} bytes.",
                    [nameof(Password)]);
            }

            // Only new passwords are checked; accounts that already use one can still sign in.
            if (Password != null && CommonPasswords.Contains(Password))
            {
                yield return new ValidationResult(
                    "This password is too common. Choose one that is harder to guess.",
                    [nameof(Password)]);
            }
        }
    }
}
