using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// Published, DbGate opens each Redis at the address the Redis resource gives, whose scheme follows its endpoint. The
/// published Redis has no TLS, so DbGate given a rediss:// address of its own never opens it.
/// </summary>
[TestClass]
public class PublishedDbGateReachesRedisTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task PublishedDbGate_Should_OpenEachRedisWithoutTls()
    {
        var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
            ["--operation", "publish", "--publisher", "manifest",
             "--output-path", Path.Combine(Path.GetTempPath(), $"aspire-manifest-{Guid.NewGuid():N}.json")],
            TestContext.CancellationToken);

        var dbGate = builder.Resources.OfType<DbGateContainerResource>().Single();
        var environment = await dbGate.GetEnvironmentVariableValuesAsync(DistributedApplicationOperation.Publish);

        var redisResources = builder.Resources.OfType<RedisResource>().ToArray();
        Assert.IsNotEmpty(redisResources, "The published app has no Redis, so there is nothing for DbGate to open.");

        foreach (var redis in redisResources)
        {
            Assert.IsFalse(redis.PrimaryEndpoint.EndpointAnnotation.TlsEnabled, $"The published {redis.Name} serves TLS, which DbGate doesn't trust.");

            Assert.AreEqual(redis.UriExpression.ValueExpression, environment.GetValueOrDefault($"URL_{redis.Name.Replace('-', '_')}"),
                $"Published DbGate opens {redis.Name} at an address of its own, not the one {redis.Name} serves.");
        }
    }
}
