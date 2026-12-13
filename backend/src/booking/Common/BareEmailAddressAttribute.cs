using System.ComponentModel.DataAnnotations;

namespace booking.Common
{
    // [EmailAddress] only looks for one "@", so it lets through "any text <someone@example.com>". A mail
    // server delivers that to the address in brackets: each new text would be a new "address" for the limit
    // per recipient, and would appear in the header of our email.
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class BareEmailAddressAttribute : ValidationAttribute
    {
        private const string NotInABareAddress = "<>()[]\\,;:\"";

        public override bool IsValid(object? value) =>
            value is not string email
            || !email.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || NotInABareAddress.Contains(c));
    }
}
