using Microsoft.Extensions.Options;

namespace booking.Services.Payments
{
    // Sends the refunds that are due. The database is the queue: a refund is recorded together with the
    // cancellation that causes it and stays due until the provider has accepted it.
    public class RefundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly PaymentOptions _options;
        private readonly ILogger<RefundService> _logger;

        public RefundService(
            IServiceScopeFactory scopes, IOptions<PaymentOptions> options, ILogger<RefundService> logger)
        {
            _scopes = scopes;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.RefundInBackground)
            {
                return;
            }

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.RefundSweepSeconds));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var payments = scope.ServiceProvider.GetRequiredService<IPaymentService>();
                    var sent = await payments.SendDueRefundsAsync(stoppingToken);
                    if (sent > 0)
                    {
                        _logger.LogInformation("Sent {Count} refunds.", sent);
                    }
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(exception, "Sending refunds failed.");
                }
            }
        }
    }
}
