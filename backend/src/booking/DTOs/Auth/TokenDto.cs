namespace booking.DTOs.Auth
{
    public class TokenDto
    {
        public required string AccessToken { get; set; }
        public required string RefreshToken { get; set; }
        public string TokenType { get; set; } = "Bearer";

        // Lifetime of the access token in seconds.
        public int ExpiresIn { get; set; }
    }
}
