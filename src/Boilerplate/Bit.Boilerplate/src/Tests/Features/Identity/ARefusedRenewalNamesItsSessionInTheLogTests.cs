using Microsoft.Extensions.Logging;

namespace Boilerplate.Tests.Features.Identity;

[TestClass]
public class ARefusedRenewalNamesItsSessionInTheLogTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>Someone asks why they were signed out, and the log is searched for their id.</summary>
    [TestMethod]
    public async Task ARefusedRenewal_Should_NameItsUserAndSession()
    {
        using var log = new KeptLog();
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        server.ApiApp.Services.GetRequiredService<ILoggerFactory>().AddProvider(log);

        await using var device = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(device, TestContext.CancellationToken);
        var refreshToken = await device.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");
        var sessionId = IAuthTokenProvider.ParseAccessToken(refreshToken, validateExpiry: false).GetSessionId();

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.IgnoreQueryFilters().Where(session => session.Id == sessionId).ExecuteDeleteAsync(TestContext.CancellationToken);
        }

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => device.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken }, TestContext.CancellationToken));

        var entry = Assert.ContainsSingle(log.Entries.Where(entry => entry.Contains("User session has been deleted.", StringComparison.Ordinal)));

        Assert.Contains($"{userId}", entry);
        Assert.Contains($"{sessionId}", entry);
    }
}
