using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace booking.Infrastructure
{
    // Behind a proxy or the web server, every request arrives from their address, and limits counted by
    // address would be shared by everyone. X-Forwarded-For carries the client's address, but anyone can
    // send it, so it is read only from the proxies named in "ForwardedHeaders". Naming none reads nothing.
    public static class TrustedProxies
    {
        public static IServiceCollection AddTrustedProxies(this IServiceCollection services, IConfiguration configuration)
        {
            var section = configuration.GetSection("ForwardedHeaders");
            // A value that cannot be read stops the application here instead of silently trusting less.
            var proxies = (section.GetSection("KnownProxies").Get<string[]>() ?? []).Select(IPAddress.Parse).ToList();
            var networks = (section.GetSection("KnownNetworks").Get<string[]>() ?? [])
                .Select(network => System.Net.IPNetwork.Parse(network)).ToList();

            services.Configure<ForwardedHeadersOptions>(options =>
            {
                // The defaults trust the local machine; only what is configured is trusted here.
                options.KnownProxies.Clear();
                options.KnownIPNetworks.Clear();
                foreach (var proxy in proxies)
                {
                    options.KnownProxies.Add(proxy);
                }

                foreach (var network in networks)
                {
                    options.KnownIPNetworks.Add(network);
                }

                // With no known proxy the middleware would accept the header from anyone.
                options.ForwardedHeaders = proxies.Count + networks.Count > 0
                    ? ForwardedHeaders.XForwardedFor
                    : ForwardedHeaders.None;
            });

            return services;
        }
    }
}
