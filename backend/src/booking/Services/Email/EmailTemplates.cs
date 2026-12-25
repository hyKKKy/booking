namespace booking.Services.Email
{
    // Plain text, in English only. No text typed by a user goes in, except the name of a hotel that
    // an admin has approved: otherwise anyone could put their own words into an email we send.
    public static class EmailTemplates
    {
        public static (string Subject, string Body) Confirmation(string webBaseUrl, string token) => (
            "Confirm your email",
            $"""
            Confirm the email address of your BooKing account:

            {Link(webBaseUrl, "confirm-email", token)}

            Sign in with this account to finish. The link works for {(int)EmailLimits.ConfirmationLinkLifetime.TotalHours} hours.
            If you did not create the account, ignore this message and do not follow the link.
            """);

        public static (string Subject, string Body) PasswordReset(string webBaseUrl, string token) => (
            "Reset your BooKing password",
            $"""
            Choose a new password for your BooKing account:

            {Link(webBaseUrl, "reset-password", token)}

            The link works once, for {(int)EmailLimits.PasswordResetLinkLifetime.TotalMinutes} minutes.
            If you did not ask for it, ignore this message: your password has not changed.
            """);

        public static (string Subject, string Body) Invitation(
            string webBaseUrl, string token, string? approvedHotelName, int lifetimeDays) => (
            "You are invited to manage a property on BooKing",
            $"""
            You are invited to the team of {(approvedHotelName is null ? "a property" : $"\"{approvedHotelName}\"")} on BooKing:

            {Link(webBaseUrl, "invitations", token)}

            Sign in or create an account with this email address, confirm it, then accept.
            The link works for {lifetimeDays} days. If you did not expect it, ignore this message.
            """);

        // The token follows "#", which browsers never send to a server.
        private static string Link(string webBaseUrl, string page, string token) =>
            $"{webBaseUrl.TrimEnd('/')}/{page}#token={token}";
    }
}
