using Microsoft.Extensions.Options;

namespace booking.Services.Email
{
    // Sends the queued emails. The database is the queue, so nothing is lost on a restart.
    public class EmailSenderService(
        IServiceScopeFactory scopes, IOptions<EmailOptions> options, ILogger<EmailSenderService> logger)
        : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!options.Value.SendInBackground)
            {
                return;
            }

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.SendSweepSeconds));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await scope.ServiceProvider.GetRequiredService<IEmailOutbox>().SendDueAsync(stoppingToken);
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(exception, "Sending emails failed.");
                }
            }
        }
    }
}
