using System.Text.Json.Serialization;
using booking.Entities.Enums;

namespace booking.DTOs.Members
{
    public class MemberDto
    {
        public Guid UserId { get; set; }
        public required string Name { get; set; }
        public required string Email { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<MemberRole>))]
        public MemberRole Role { get; set; }
    }
}
