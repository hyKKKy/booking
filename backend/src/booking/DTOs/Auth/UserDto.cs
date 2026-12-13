using System.Text.Json.Serialization;
using booking.Entities.Enums;

namespace booking.DTOs.Auth
{
    public class UserDto
    {
        public Guid Id { get; set; }
        public required string Name { get; set; }
        public required string Email { get; set; }
        public bool EmailConfirmed { get; set; }

        [JsonConverter(typeof(JsonStringEnumConverter<Role>))]
        public Role Role { get; set; }
    }
}
