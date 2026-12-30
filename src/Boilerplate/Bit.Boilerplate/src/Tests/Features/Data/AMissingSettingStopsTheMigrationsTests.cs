using Microsoft.Extensions.Options;
using Boilerplate.Server.Api.Infrastructure.Data;

namespace Boilerplate.Tests.Features.Data;

[TestClass]
public class AMissingSettingStopsTheMigrationsTests
{
    /// <summary>
    /// A setting nobody gave a new version stops its deployment before the database changes, not once the new container starts.
    /// </summary>
    [TestMethod]
    public async Task AMissingSetting_Should_StopTheMigrations()
    {
        await using var server = new AppTestServer();
        server.Build(configureTestConfiguration: configuration => configuration["UserProfileImagesDir"] = "");
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var error = await Assert.ThrowsExactlyAsync<OptionsValidationException>(() => DeploymentMigrations.Run(dbContext, targetMigration: null));

        Assert.Contains("UserProfileImagesDir", error.Message);
    }
}
