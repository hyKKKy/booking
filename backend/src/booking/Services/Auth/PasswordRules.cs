using System.ComponentModel.DataAnnotations;
using System.Text;
using booking.Common;

namespace booking.Services.Auth
{
    // The rules for a NEW password, shared by registration, reset and change. Sign-in checks only the size,
    // so that accounts made under older rules can still sign in.
    public static class PasswordRules
    {
        public static IEnumerable<ValidationResult> Validate(string? password, string memberName)
        {
            if (password is null)
            {
                yield break;
            }

            if (new System.Globalization.StringInfo(password).LengthInTextElements < UserLimits.PasswordMin)
            {
                yield return new ValidationResult(
                    $"Password must be at least {UserLimits.PasswordMin} characters long.", [memberName]);
            }

            if (Encoding.UTF8.GetByteCount(password) > UserLimits.PasswordMaxBytes)
            {
                yield return new ValidationResult(
                    $"Password cannot be longer than {UserLimits.PasswordMaxBytes} bytes.", [memberName]);
            }

            if (CommonPasswords.Contains(password))
            {
                yield return new ValidationResult(
                    "This password is too common. Choose one that is harder to guess.", [memberName]);
            }
        }
    }
}
