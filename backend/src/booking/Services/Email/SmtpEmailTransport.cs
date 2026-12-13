using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace booking.Services.Email
{
    // https://github.com/jstedfast/MailKit
    public class SmtpEmailTransport(IOptions<EmailOptions> options) : IEmailTransport
    {
        private const int TimeoutMilliseconds = 30_000;

        public async Task SendAsync(OutgoingEmail email, CancellationToken cancellationToken)
        {
            var settings = options.Value;

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
            message.To.Add(MailboxAddress.Parse(email.Recipient));
            message.Subject = email.Subject;
            message.Body = new TextPart("plain") { Text = email.Body };

            using var client = new SmtpClient { Timeout = TimeoutMilliseconds };
            var security = settings.Security switch
            {
                SmtpSecurity.StartTls => SecureSocketOptions.StartTls,
                SmtpSecurity.SslOnConnect => SecureSocketOptions.SslOnConnect,
                _ => SecureSocketOptions.None
            };
            await client.ConnectAsync(settings.Host, settings.Port, security, cancellationToken);
            if (!string.IsNullOrEmpty(settings.UserName))
            {
                await client.AuthenticateAsync(settings.UserName, settings.Password ?? "", cancellationToken);
            }

            await client.SendAsync(new SendRequest(message), cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);
        }
    }
}
