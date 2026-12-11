using Microsoft.Extensions.Time.Testing;

namespace booking.IntegrationTests.Infrastructure
{
    // FakeTimeProvider cannot go back in time, but the application holds one TimeProvider for the whole run.
    // This wrapper lets every test start with a fresh fake clock.
    public sealed class SwitchableTimeProvider(FakeTimeProvider initial) : TimeProvider
    {
        public FakeTimeProvider Current { get; set; } = initial;

        public override DateTimeOffset GetUtcNow() => Current.GetUtcNow();

        public override TimeZoneInfo LocalTimeZone => Current.LocalTimeZone;

        public override long GetTimestamp() => Current.GetTimestamp();

        public override long TimestampFrequency => Current.TimestampFrequency;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) =>
            Current.CreateTimer(callback, state, dueTime, period);
    }
}
