using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using booking.Common;
using booking.Entities.Enums;

namespace booking.DTOs.Invitations
{
    public class CreateInvitationDto
    {
        [Required(ErrorMessage = "Email is required.")]
        [StringLength(UserLimits.EmailMax, ErrorMessage = "Email cannot exceed {1} characters.")]
        [EmailAddress(ErrorMessage = "Email is not valid.")]
        [BareEmailAddress(ErrorMessage = "Email is not valid.")]
        public required string Email { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<MemberRole>))]
        [EnumDataType(typeof(MemberRole), ErrorMessage = "Role must be Owner or Manager.")]
        public required MemberRole Role { get; set; }
    }

    public class InvitationDto
    {
        public Guid Id { get; set; }
        public required string Email { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<MemberRole>))]
        public MemberRole Role { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
    }

    // The only answer that carries the token: it cannot be read again later.
    public class CreatedInvitationDto : InvitationDto
    {
        public required string Token { get; set; }

        // False when the address is at its daily limit; the owner can still pass the link on.
        public bool EmailSent { get; set; }
    }

    // In the body rather than the address, so that it does not end up in request logs.
    public class InvitationTokenDto
    {
        [Required(ErrorMessage = "Token is required.")]
        [StringLength(InvitationLimits.TokenMax, ErrorMessage = "Token cannot exceed {1} characters.")]
        public required string Token { get; set; }
    }

    public class InvitationPreviewDto
    {
        public required string HotelName { get; set; }
        public required string City { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<MemberRole>))]
        public MemberRole Role { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
    }

    public class AcceptedInvitationDto
    {
        public Guid HotelId { get; set; }
    }
}
