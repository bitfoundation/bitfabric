using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// Docker keeps everything a container prints unless its service says how much, and those logs fill the server's disk.
/// </summary>
[TestClass]
public class PublishedServicesLimitTheirLogsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task EveryPublishedService_Should_LimitItsLogs()
    {
        var folder = Directory.CreateTempSubdirectory("aspire-publish-");

        try
        {
            var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
                ["--operation", "publish", "--step", "publish-compose", "--output-path", folder.FullName], TestContext.CancellationToken);

            await using var app = await builder.BuildAsync(TestContext.CancellationToken);
            await app.RunAsync(TestContext.CancellationToken);

            var composeFile = await File.ReadAllLinesAsync(Path.Combine(folder.FullName, "docker-compose.yaml"), TestContext.CancellationToken);
            var services = composeFile.Count(line => line.StartsWith("    image:"));

            Assert.AreNotEqual(0, services);
            Assert.AreEqual(services, composeFile.Count(line => line.Contains("max-size:")), "A published service has no limit for its logs.");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
