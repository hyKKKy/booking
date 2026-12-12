using System.Net;
using booking.Infrastructure;

namespace booking.UnitTests
{
    public class RateLimitKeyTests
    {
        [Fact]
        public void IPv4_IsUsedAsIs() =>
            Assert.Equal("203.0.113.7", RateLimitingExtensions.NormalizeAddress(IPAddress.Parse("203.0.113.7")));

        [Fact]
        public void IPv4MappedIPv6_CountsAsTheIPv4Address() =>
            Assert.Equal("203.0.113.7", RateLimitingExtensions.NormalizeAddress(IPAddress.Parse("::ffff:203.0.113.7")));

        [Fact]
        public void IPv6_SameNetwork_GivesTheSameKey()
        {
            var first = RateLimitingExtensions.NormalizeAddress(IPAddress.Parse("2001:db8:1:2:aaaa:bbbb:cccc:dddd"));
            var second = RateLimitingExtensions.NormalizeAddress(IPAddress.Parse("2001:db8:1:2:1:2:3:4"));

            Assert.Equal(first, second);
            Assert.EndsWith("/64", first);
        }

        [Fact]
        public void IPv6_DifferentNetworks_GiveDifferentKeys()
        {
            var first = RateLimitingExtensions.NormalizeAddress(IPAddress.Parse("2001:db8:1:2::1"));
            var second = RateLimitingExtensions.NormalizeAddress(IPAddress.Parse("2001:db8:1:3::1"));

            Assert.NotEqual(first, second);
        }

        [Fact]
        public void MissingAddress_UsesAKeyThatCannotBeConfusedWithAnAddress() =>
            Assert.Equal("unknown", RateLimitingExtensions.NormalizeAddress(null));
    }
}
