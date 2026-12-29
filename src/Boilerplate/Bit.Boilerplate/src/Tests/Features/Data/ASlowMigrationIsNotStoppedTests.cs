using Boilerplate.Server.Api.Infrastructure.Data;

namespace Boilerplate.Tests.Features.Data;

[TestClass]
public class ASlowMigrationIsNotStoppedTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A command of a deployment's migrations, such as an index on a large table, isn't stopped after the driver's 30 seconds.
    /// </summary>
    [TestMethod]
    public async Task ASlowMigration_Should_NotBeStopped()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await DeploymentMigrations.Run(dbContext, targetMigration: null);

        Assert.IsGreaterThan(30, dbContext.Database.GetCommandTimeout() ?? 30, "A migration's command is stopped after the driver's 30 seconds.");
    }
}
