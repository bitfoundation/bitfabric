using System.Data.Common;
using Bit.Fabric.Server.Api.Infrastructure.Data;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// <c>DoNotParallelize</c>: the servers run as Production, and the environment is one value for the whole test process.
/// </summary>
[TestClass, DoNotParallelize]
public class ADeployedAppStartsWithItsOwnAdminTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A new database outside Development gets one account: the global admin the settings name, who has no password and signs
    /// in with a mailed code. Without that email its deployment stops, and the next one, with it, goes on from there. A
    /// database that has accounts gets none.
    /// </summary>
    [TestMethod]
    public async Task ADeployedAppStartsWithItsOwnAdmin()
    {
        var cancellationToken = TestContext.CancellationToken;

        TestsAssemblyInitializer.EnsureStarted();
        const string databaseSetting = "ConnectionStrings:postgresdb";
        var newDatabase = new DbConnectionStringBuilder { ConnectionString = TestsAssemblyInitializer.ConnectionStrings[databaseSetting] };
        newDatabase["Database"] = $"{newDatabase["Database"]}-{Guid.NewGuid():N}";

        // With a tag, which the app's lookup of an email leaves out.
        var email = $"first.admin+{Guid.NewGuid():N}@bitfabric.co";

        var refusal = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Deploy(firstAdminEmail: null));
        Assert.Contains("Identity:FirstAdminEmail", refusal.Message);

        await Deploy(email);
        await Deploy(email);

        await using var server = new AppTestServer { EnvironmentName = Environments.Production }.Build(configureTestConfiguration: configuration => configuration[databaseSetting] = newDatabase.ConnectionString);

        try
        {
            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                var admin = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Users.SingleAsync(cancellationToken);
                Assert.AreEqual(email, admin.Email);
                Assert.IsNull(admin.PasswordHash);
            }

            await server.Start(cancellationToken);
            await using var client = server.CreateAppClient();

            await client.GetController<IIdentityController>().SendOtp(new() { Email = email }, null, cancellationToken);
            var code = await server.WaitForCapturedEmail(email, e => e.Kind is CapturedEmailKind.Otp, cancellationToken);
            await client.AuthManager.SignIn(new() { Email = email, Otp = code.Token }, cancellationToken);

            var user = (await client.AuthManager.GetAuthenticationStateAsync()).User;
            Assert.IsTrue(user.IsInRole(AppRoles.GlobalAdmin));
        }
        finally
        {
            await server.WebApp.StopAsync(CancellationToken.None);
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync(CancellationToken.None);
        }

        // What a deployment's one-shot migrations service runs.
        async Task Deploy(string? firstAdminEmail)
        {
            var settings = new Dictionary<string, string?>([.. TestsAssemblyInitializer.ConnectionStrings, .. AppTestServer.DeploymentSettings])
            {
                [databaseSetting] = newDatabase.ConnectionString,
                ["Identity:FirstAdminEmail"] = firstAdminEmail,
                ["MigrateDatabaseAndExit"] = "true",
                ["environment"] = Environments.Production
            };

            try
            {
                await Server.Api.Program.Main([$"--contentRoot={AppTestServer.ProjectDirectoryOf("Bit.Fabric.Server.Api")}", .. settings.Select(setting => $"--{setting.Key}={setting.Value}")]);
            }
            finally
            {
                AppEnvironment.Set(Environments.Development);
            }
        }
    }
}
