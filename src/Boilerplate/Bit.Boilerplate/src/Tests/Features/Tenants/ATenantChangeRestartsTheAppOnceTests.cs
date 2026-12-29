using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// The pages on screen show the tenant they were opened in, so the app is rebuilt when that changes: once when the user
/// switches, and also when a plain renewal brings another tenant, such as after leaving the current one on another device.
/// </summary>
[TestClass]
public class ATenantChangeRestartsTheAppOnceTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("switched", 1)]
    [DataRow("left elsewhere", 1)]
    [DataRow("nothing", 0)]
    public async Task TheApp_Should_RestartOnceForAnotherTenant(string change, int restarts)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);
        await using var client = server.CreateAppClient();

        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var (current, other) = (await AddTenant(server, userId), await AddTenant(server, userId));
        Assert.IsTrue(await client.AuthManager.SwitchTenant(current, cancellationToken));

        var restarted = 0;
        var unsubscribe = client.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SOFT_RESTART, async _ => restarted++);

        try
        {
            if (change is "switched")
            {
                Assert.IsTrue(await client.AuthManager.SwitchTenant(other, cancellationToken));
            }
            else
            {
                if (change is "left elsewhere")
                {
                    await using var scope = server.ApiApp.Services.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.IgnoreQueryFilters()
                        .Where(session => session.UserId == userId)
                        .ExecuteUpdateAsync(session => session.SetProperty(s => s.TenantId, other), cancellationToken);
                }

                await client.AuthManager.RefreshToken(requestedBy: "the next call");
            }

            Assert.AreEqual(change is "nothing" ? current : other, (await client.AuthManager.GetAuthenticationStateAsync()).User.GetTenantId());
            Assert.AreEqual(restarts, restarted, "Times the app was rebuilt.");
        }
        finally
        {
            unsubscribe();
        }
    }

    private async Task<Guid> AddTenant(AppTestServer server, Guid userId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var name = $"t{Guid.NewGuid():N}";
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = name, Title = name, IsActive = true };

        await dbContext.Tenants.AddAsync(tenant, TestContext.CancellationToken);
        await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenant.Id, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return tenant.Id;
    }
}
