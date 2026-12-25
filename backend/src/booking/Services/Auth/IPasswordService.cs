using booking.Common;

namespace booking.Services.Auth
{
    public interface IPasswordService
    {
        // Sends a reset link when the address belongs to an account. Says nothing either way, so that the
        // caller cannot learn which addresses are registered.
        Task RequestResetAsync(string email, CancellationToken cancellationToken);

        // Sets a new password for the account the link was made for. The link works once. Receiving it proves
        // the owner reads the mailbox, so it also confirms the address and ends a lockout. All sessions end.
        Task<Result> ResetAsync(string token, string newPassword, CancellationToken cancellationToken);

        // Sets a new password for a signed-in user who knows the current one. All sessions end, including
        // this one; the caller starts a new one.
        Task<Result> ChangeAsync(
            Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken);
    }
}
