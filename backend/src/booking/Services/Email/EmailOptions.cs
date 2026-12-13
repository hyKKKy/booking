using System.ComponentModel.DataAnnotations;

namespace booking.Services.Email
{
    public enum SmtpSecurity
    {
        None,
        StartTls,
        SslOnConnect
    }

    // The "Email" section. Any SMTP provider works; in development it is Mailpit from docker compose.
    public class EmailOptions
    {
        public const string SectionName = "Email";

        [Required]
        public string Host { get; set; } = "";

        [Range(1, 65535)]
        public int Port { get; set; } = 587;

        public SmtpSecurity Security { get; set; } = SmtpSecurity.StartTls;

        public string? UserName { get; set; }
        public string? Password { get; set; }

        [Required, EmailAddress]
        public string FromAddress { get; set; } = "";

        [Required]
        public string FromName { get; set; } = "BooKing";

        // The address of the web app: links in emails point there.
        [Required, Url]
        public string WebBaseUrl { get; set; } = "";

        [Range(1, 3600)]
        public int SendSweepSeconds { get; set; } = 5;

        public bool SendInBackground { get; set; } = true;
    }
}
