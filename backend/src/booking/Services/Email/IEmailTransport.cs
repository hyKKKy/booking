namespace booking.Services.Email
{
    public record OutgoingEmail(string Recipient, string Subject, string Body);

    // Hands one message to the mail server; throws when the server does not take it.
    public interface IEmailTransport
    {
        Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken);
    }
}
