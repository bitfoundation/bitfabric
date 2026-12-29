using Aspire.Hosting;
using Aspire.Hosting.Testing;

namespace Boilerplate.Tests.Features.AppHost;

/// <summary>
/// SQL Server's image runs the Developer edition unless its service names another, and that one isn't licensed for production.
/// </summary>
[TestClass]
public class PublishedSqlServerRunsExpressTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("FastTest")]
    public async Task PublishedSqlServer_Should_RunExpress()
    {
        var folder = Directory.CreateTempSubdirectory("aspire-publish-");

        try
        {
            var builder = await DistributedApplicationTestingBuilder.CreateAsync<Program>(
                ["--operation", "publish", "--step", "publish-compose", "--output-path", folder.FullName], TestContext.CancellationToken);

            await using var app = await builder.BuildAsync(TestContext.CancellationToken);
            await app.RunAsync(TestContext.CancellationToken);

            Assert.Contains("MSSQL_PID: \"Express\"", await File.ReadAllTextAsync(Path.Combine(folder.FullName, "docker-compose.yaml"), TestContext.CancellationToken));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }
}
