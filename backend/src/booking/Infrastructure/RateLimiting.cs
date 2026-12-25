using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Sockets;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace booking.Infrastructure
{
    // Requests allowed per minute and per client. Values come from the "RateLimiting" section;
    // a missing, zero or negative value stops the application at startup.
    public class RateLimitOptions
    {
        public const string SectionName = "RateLimiting";

        [Range(1, 1_000_000)]
        public int AuthPerMinute { get; set; } = 10;

        // Refresh and logout: a signed-in client calls them on its own, several users may share an address.
        [Range(1, 1_000_000)]
        public int SessionPerMinute { get; set; } = 30;

        [Range(1, 1_000_000)]
        public int SearchPerMinute { get; set; } = 60;

        [Range(1, 1_000_000)]
        public int BookingWritePerMinute { get; set; } = 10;

        [Range(1, 1_000_000)]
        public int BookingReadPerMinute { get; set; } = 60;

        [Range(1, 1_000_000)]
        public int PartnerWritePerMinute { get; set; } = 30;

        // Requests that send an email to the caller.
        [Range(1, 1_000_000)]
        public int EmailPerMinute { get; set; } = 3;

        // Photo files. One page shows many of them.
        [Range(1, 1_000_000)]
        public int MediaPerMinute { get; set; } = 600;

        // Calls from the payment provider. Generous, because its servers share a few addresses and a refused
        // delivery is retried later; this only stops someone hammering the signature check.
        [Range(1, 1_000_000)]
        public int WebhookPerMinute { get; set; } = 600;
    }

    public static class RateLimitPolicies
    {
        public const string Auth = "auth";
        public const string Session = "session";
        public const string Search = "search";
        public const string BookingWrite = "booking-write";
        public const string BookingRead = "booking-read";
        public const string PartnerWrite = "partner-write";
        public const string Email = "email";
        public const string Media = "media";
        public const string Webhook = "webhook";
    }

    public static class RateLimitingExtensions
    {
        public static IServiceCollection AddApiRateLimiting(this IServiceCollection services)
        {
            services.AddOptions<RateLimitOptions>()
                .BindConfiguration(RateLimitOptions.SectionName)
                .ValidateDataAnnotations()
                .ValidateOnStart();

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Login and register: counted per IP address, because the caller is not known yet.
                options.AddPolicy(RateLimitPolicies.Auth, context =>
                    FixedWindow($"auth:{ClientKey(context)}", Limits(context).AuthPerMinute));

                options.AddPolicy(RateLimitPolicies.Session, context =>
                    FixedWindow($"session:{ClientKey(context)}", Limits(context).SessionPerMinute));

                options.AddPolicy(RateLimitPolicies.Search, context =>
                    FixedWindow($"search:{ClientKey(context)}", Limits(context).SearchPerMinute));

                // Bookings are counted per signed-in user, so people behind one address do not block each other.
                // Writes (create, cancel, confirm) and reads have separate counters: polling must not use up
                // the quota for creating a booking.
                options.AddPolicy(RateLimitPolicies.BookingWrite, context =>
                    FixedWindow($"booking-write:{UserOrClient(context)}", Limits(context).BookingWritePerMinute));

                options.AddPolicy(RateLimitPolicies.BookingRead, context =>
                    FixedWindow($"booking-read:{UserOrClient(context)}", Limits(context).BookingReadPerMinute));

                // Changes to hotels, rooms, prices and members, per signed-in user.
                options.AddPolicy(RateLimitPolicies.PartnerWrite, context =>
                    FixedWindow($"partner-write:{UserOrClient(context)}", Limits(context).PartnerWritePerMinute));

                options.AddPolicy(RateLimitPolicies.Email, context =>
                    FixedWindow($"email:{UserOrClient(context)}", Limits(context).EmailPerMinute));

                options.AddPolicy(RateLimitPolicies.Media, context =>
                    FixedWindow($"media:{ClientKey(context)}", Limits(context).MediaPerMinute));

                options.AddPolicy(RateLimitPolicies.Webhook, context =>
                    FixedWindow($"webhook:{ClientKey(context)}", Limits(context).WebhookPerMinute));

                options.OnRejected = async (context, cancellationToken) =>
                {
                    var response = context.HttpContext.Response;
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                    {
                        response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(
                            System.Globalization.CultureInfo.InvariantCulture);
                    }

                    response.StatusCode = StatusCodes.Status429TooManyRequests;
                    await response.WriteAsJsonAsync(new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Title = "Too many requests",
                        Detail = "Too many requests. Try again later.",
                        Extensions = { ["traceId"] = context.HttpContext.TraceIdentifier }
                    }, options: null, contentType: "application/problem+json", cancellationToken);
                };
            });

            return services;
        }

        private static RateLimitOptions Limits(HttpContext context) =>
            context.RequestServices.GetRequiredService<IOptions<RateLimitOptions>>().Value;

        private static RateLimitPartition<string> FixedWindow(string key, int permitsPerMinute) =>
            RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });

        // Behind a reverse proxy this is the proxy address: every client would share one counter until
        // forwarded headers are configured with explicit known proxies. Limits are per application instance.
        internal static string ClientKey(HttpContext context) => NormalizeAddress(context.Connection.RemoteIpAddress);

        // IPv4-mapped IPv6 addresses count as IPv4; an IPv6 client counts as its whole /64 network,
        // so rotating addresses inside one network does not give a fresh counter each time.
        public static string NormalizeAddress(IPAddress? address)
        {
            if (address is null)
            {
                return "unknown";
            }

            if (address.IsIPv4MappedToIPv6)
            {
                address = address.MapToIPv4();
            }

            if (address.AddressFamily != AddressFamily.InterNetworkV6)
            {
                return address.ToString();
            }

            var bytes = address.GetAddressBytes();
            Array.Clear(bytes, 8, 8);
            return new IPAddress(bytes) + "/64";
        }

        private static string UserOrClient(HttpContext context)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            return userId is null ? $"ip:{ClientKey(context)}" : $"user:{userId}";
        }
    }
}
