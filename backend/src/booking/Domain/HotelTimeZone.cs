using System.Collections.Concurrent;
using booking.Common;

namespace booking.Domain
{
    // A hotel's "today" is the date at the hotel, not in UTC: a guest arriving at 01:00 local time is arriving today.
    public static class HotelTimeZone
    {
        public const string Default = "UTC";

        // Time zones are looked up by name often and never change while the process runs.
        // Only names that exist are kept: the name comes from requests, so remembering unknown ones
        // would let a caller fill the memory.
        private static readonly ConcurrentDictionary<string, TimeZoneInfo> Known = new();

        public static bool IsValid(string? id) => !string.IsNullOrWhiteSpace(id) && Find(id) != null;

        public static DateOnly Today(TimeProvider timeProvider, string? id)
        {
            // A stored name that this machine does not know falls back to UTC rather than failing every booking.
            var zone = (id == null ? null : Find(id)) ?? TimeZoneInfo.Utc;
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), zone).DateTime);
        }

        // The earliest "today" anywhere on Earth (UTC-12). A search before any hotel is known cannot be stricter.
        public static DateOnly EarliestToday(TimeProvider timeProvider) =>
            DateOnly.FromDateTime(timeProvider.GetUtcNow().AddHours(-12).UtcDateTime);

        private static TimeZoneInfo? Find(string id)
        {
            if (Known.TryGetValue(id, out var known))
            {
                return known;
            }

            // On Linux a name is a path below the zone database, so it must not be able to leave it.
            if (id.Length > HotelLimits.TimeZoneMax || id.StartsWith('/') || id.Contains("..")
                || id.AsSpan().IndexOfAny('\\', ':', '\0') >= 0
                || !TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
            {
                return null;
            }

            return Known.GetOrAdd(id, zone);
        }
    }
}
