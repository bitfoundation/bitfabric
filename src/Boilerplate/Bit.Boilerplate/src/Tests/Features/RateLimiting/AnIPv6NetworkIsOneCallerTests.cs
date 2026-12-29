using Boilerplate.Server.Api.Infrastructure.RequestPipeline;

namespace Boilerplate.Tests.Features.RateLimiting;

/// <summary>A home or a server holds a whole IPv6 /64, so its addresses share one allowance.</summary>
[TestClass]
public class AnIPv6NetworkIsOneCallerTests
{
    [TestMethod, TestCategory("FastTest")]
    [DataRow("2001:db8:0:1::1", "2001:db8:0:1:ffff:ffff:ffff:ffff", true)]
    [DataRow("2001:db8:0:1::1", "2001:db8:0:2::1", false)]
    [DataRow("203.0.113.7", "203.0.113.8", false)]
    [DataRow("::ffff:203.0.113.7", "::ffff:203.0.113.8", false)]
    public void AddressesOfOneNetwork_Should_ShareAnAllowance(string one, string other, bool shared)
    {
        Assert.AreEqual(shared, KeyOf(one) == KeyOf(other));
    }

    private static string KeyOf(string address)
        => RateLimitOptionsExtensions.GetPartitionKey(new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse(address) } });
}
