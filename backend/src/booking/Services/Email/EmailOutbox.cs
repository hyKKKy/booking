using booking.Data;
using booking.Entities;
using booking.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace booking.Services.Email
{
    public class EmailOutbox(
        AppDbContext context,
        IEmailTransport transport,
        TimeProvider time,
        ILogger<EmailOutbox> logger) : IEmailOutbox
    {
        public async Task<bool> EnqueueAsync(
            string recipient, EmailKind kind, string subject, string body, CancellationToken cancellationToken)
        {
            if (context.Database.CurrentTransaction is null)
            {
                throw new InvalidOperationException("An email must be queued inside a transaction.");
            }

            // Held until the transaction ends, so parallel requests cannot pass the daily limit together.
            await context.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({recipient}, 0))", cancellationToken);

            var now = time.GetUtcNow();
            var dayAgo = now.AddDays(-1);
            int recent = await context.EmailMessages.CountAsync(
                m => m.Recipient == recipient && m.Kind == kind && m.CreatedAt > dayAgo, cancellationToken);
            if (recent >= EmailLimits.PerRecipientPerDay)
            {
                return false;
            }

            context.EmailMessages.Add(new EmailMessage
            {
                Recipient = recipient,
                Kind = kind,
                Subject = subject,
                Body = body,
                CreatedAt = now,
                NextAttemptAt = now
            });
            await context.SaveChangesAsync(cancellationToken);
            return true;
        }

        public async Task<int> SendDueAsync(CancellationToken cancellationToken)
        {
            var now = time.GetUtcNow();
            var keepAfter = now - EmailLimits.Retention;
            await context.EmailMessages
                .Where(m => (m.SentAt != null || m.FailedAt != null) && m.CreatedAt < keepAfter)
                .ExecuteDeleteAsync(cancellationToken);

            var due = await context.EmailMessages
                .AsNoTracking()
                .Where(m => m.SentAt == null && m.FailedAt == null && m.NextAttemptAt <= now)
                .OrderBy(m => m.NextAttemptAt)
                .Take(EmailLimits.BatchSize)
                .ToListAsync(cancellationToken);

            int sent = 0;
            foreach (var message in due)
            {
                if (await TrySendAsync(message, cancellationToken))
                {
                    sent++;
                }
            }

            return sent;
        }

        private async Task<bool> TrySendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            var now = time.GetUtcNow();
            int attempt = message.Attempts + 1;
            var delay = EmailLimits.RetryDelays[Math.Min(attempt, EmailLimits.RetryDelays.Count) - 1];
            var retryAt = now + delay;

            // Claims the message by booking its next attempt, so another instance does not send it too.
            // If this process dies here, the message becomes due again by itself.
            int claimed = await context.EmailMessages
                .Where(m => m.Id == message.Id && m.Attempts == message.Attempts && m.SentAt == null)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(m => m.Attempts, attempt).SetProperty(m => m.NextAttemptAt, retryAt),
                    cancellationToken);
            if (claimed == 0)
            {
                return false;
            }

            // The whole attempt ends before the claim does, so another instance does not start a second one.
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(EmailLimits.SendTimeout);
            try
            {
                await transport.SendAsync(
                    new OutgoingEmail(message.Recipient, message.Subject, message.Body!), timeout.Token);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Only the type: the text of an SMTP error can contain the address.
                logger.LogWarning(
                    "Email {EmailId} was not sent on attempt {Attempt}: {Error}.",
                    message.Id, attempt, exception.GetType().Name);
                if (attempt >= EmailLimits.MaxAttempts)
                {
                    await context.EmailMessages
                        .Where(m => m.Id == message.Id)
                        .ExecuteUpdateAsync(
                            set => set.SetProperty(m => m.FailedAt, now).SetProperty(m => m.Body, (string?)null),
                            cancellationToken);
                    logger.LogError("Email {EmailId} is given up.", message.Id);
                }

                return false;
            }

            // Not cancelled by a shutdown: the server has the message, and it must not be sent again.
            await context.EmailMessages
                .Where(m => m.Id == message.Id)
                .ExecuteUpdateAsync(
                    set => set.SetProperty(m => m.SentAt, now).SetProperty(m => m.Body, (string?)null),
                    CancellationToken.None);
            return true;
        }
    }
}
