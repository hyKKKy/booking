using System.ComponentModel.DataAnnotations;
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

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
            PasswordRules.Validate(Password, nameof(Password));
    }
}
