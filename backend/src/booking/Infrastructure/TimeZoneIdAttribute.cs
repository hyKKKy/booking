using System.ComponentModel.DataAnnotations;
using booking.Domain;

namespace booking.Infrastructure
{
    // A time zone name the server knows, such as "Europe/Kyiv". Empty is allowed: the caller decides what it means.
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class TimeZoneIdAttribute : ValidationAttribute
    {
        public TimeZoneIdAttribute() : base("Time zone is not valid. Use a name such as Europe/Kyiv.")
        {
        }

        public override bool IsValid(object? value) => value is null || (value is string id && HotelTimeZone.IsValid(id));
    }
}
