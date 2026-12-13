using booking.Entities.Enums;

namespace booking.Services.Email
{
    public interface IEmailOutbox
    {
        // Adds a message to the queue. Must run inside the caller's transaction. Returns false, and adds
        // nothing, when the address has already had its limit of this kind for the day.
        Task<bool> EnqueueAsync(
            string recipient, EmailKind kind, string subject, string body, CancellationToken cancellationToken);

        // Sends what is due and returns how many messages the server took.
        Task<int> SendDueAsync(CancellationToken cancellationToken);
    }
}
