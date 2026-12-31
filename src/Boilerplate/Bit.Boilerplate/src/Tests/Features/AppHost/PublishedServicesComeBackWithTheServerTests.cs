using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// Docker leaves a container stopped after the server restarts unless its service says otherwise, one the team adds to
/// the app host included.
/// </summary>
[TestClass]
public class PublishedServicesComeBackWithTheServerTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task EveryPublishedService_Should_SayWhetherItComesBack()
    {
        var folder = Directory.CreateTempSubdirectory("aspire-publish-");

        try
        {
            var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
                ["--operation", "publish", "--step", "publish-compose", "--output-path", folder.FullName], TestContext.CancellationToken);

            builder.AddContainer("added-by-the-team", "nginx");

            await using var app = await builder.BuildAsync(TestContext.CancellationToken);
            await app.RunAsync(TestContext.CancellationToken);

            var composeFile = await File.ReadAllLinesAsync(Path.Combine(folder.FullName, "docker-compose.yaml"), TestContext.CancellationToken);
            var services = composeFile.Count(line => line.StartsWith("    image:"));

            Assert.AreNotEqual(0, services);
            Assert.AreEqual(services, composeFile.Count(line => line.StartsWith("    restart:")), "A published service stays down after the server restarts.");
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
