using booking.Common;

namespace booking.Services.Auth
{
    public interface IEmailConfirmationService
    {
        // Queues the first link of a new account. Must run inside the transaction that creates it.
        Task<bool> IssueAsync(Guid userId, string email, CancellationToken cancellationToken);

        // Sends a new link; the earlier one stops working. Does nothing for a confirmed account.
        Task<Result> ResendAsync(Guid userId, CancellationToken cancellationToken);

        // Confirms the account the link was made for, and only when that account follows it.
        Task<Result> ConfirmAsync(Guid userId, string token, CancellationToken cancellationToken);
    }
}
