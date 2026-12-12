using Microsoft.Extensions.Options;

namespace booking.Services.Bookings
{
    // Releases the rooms of pending bookings whose deadline has passed.
    // Safe on several instances: each booking is expired under its row version, so only one wins.
    public class HoldExpiryService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly BookingOptions _options;
        private readonly ILogger<HoldExpiryService> _logger;

        public HoldExpiryService(
            IServiceScopeFactory scopes, IOptions<BookingOptions> options, ILogger<HoldExpiryService> logger)
        {
            _scopes = scopes;
            _options = options.Value;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            if (!_options.ExpireHoldsInBackground)
            {
                return;
            }

            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.ExpirySweepSeconds));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    // The DbContext is scoped, this service is a singleton: a new scope per sweep.
                    using var scope = _scopes.CreateScope();
                    var bookings = scope.ServiceProvider.GetRequiredService<IBookingService>();
                    var expired = await bookings.ExpireHoldsAsync(stoppingToken);
                    if (expired > 0)
                    {
                        _logger.LogInformation("Expired {Count} pending bookings.", expired);
                    }
                }
                catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
                {
                    // An unhandled exception would stop the whole application; try again next tick.
                    _logger.LogError(exception, "Expiring holds failed.");
                }
            }
        }
    }
}
