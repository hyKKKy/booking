using booking.Entities;

namespace booking.Services.Auth
{
    public interface ILoginService
    {
        // Returns the user when the password is right and the account is not locked, otherwise null.
        // Callers must not tell the client which of the two failed.
        Task<User?> CheckCredentialsAsync(string email, string password, CancellationToken cancellationToken);
    }
}
