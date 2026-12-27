using booking.Entities;

namespace booking.Services.Auth
{
    public record RotationResult(User User, string RefreshToken);

    public interface IRefreshTokenService
    {
        // Starts a new token family (a new login) and returns the token to give to the client. Null when the
        // password changed after the user was read, so that the credentials just checked no longer hold.
        Task<string?> IssueAsync(User user, CancellationToken cancellationToken);

        // Exchanges a token for a new one. Returns null when the token cannot be used.
        Task<RotationResult?> RotateAsync(string refreshToken, CancellationToken cancellationToken);

        // Ends the login the token belongs to. Unknown tokens are ignored.
        Task RevokeAsync(string refreshToken, CancellationToken cancellationToken);

        Task RevokeAllAsync(Guid userId, CancellationToken cancellationToken);
    }
}
