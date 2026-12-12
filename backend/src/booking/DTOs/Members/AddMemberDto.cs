using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using booking.Common;
using booking.Entities.Enums;

namespace booking.DTOs.Members
{
    public class AddMemberDto
    {
        [Required(ErrorMessage = "Email is required.")]
        [StringLength(UserLimits.EmailMax, ErrorMessage = "Email cannot exceed {1} characters.")]
        [EmailAddress(ErrorMessage = "Email is not valid.")]
        public required string Email { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<MemberRole>))]
        [EnumDataType(typeof(MemberRole), ErrorMessage = "Role must be Owner or Manager.")]
        public required MemberRole Role { get; set; }
    }
}
