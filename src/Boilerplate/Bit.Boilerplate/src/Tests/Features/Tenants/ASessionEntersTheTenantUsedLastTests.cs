//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// A sign-in enters the tenant the user was in last, or the one they accepted first when they were in none yet. A session
/// that started before the user had a tenant enters theirs at its next refresh, while an invitation nobody accepted yet
/// gives it none.
/// </summary>
[TestClass]
public class ASessionEntersTheTenantUsedLastTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ASessionEntersTheTenantUsedLast()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var first = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(first, cancellationToken);
        await TestAccountUtils.SetPassword(server, userId, cancellationToken);
        Assert.IsNull(await CurrentTenantId(first), "The control: the account starts with no tenant.");

        await AddTenant(server, userId, acceptedOn: null);
        await first.AuthManager.RefreshToken(requestedBy: nameof(ASessionEntersTheTenantUsedLast));
        Assert.IsNull(await CurrentTenantId(first), "An invitation nobody accepted put the session into its tenant.");

        var acceptedFirst = await AddTenant(server, userId, acceptedOn: DateTimeOffset.UtcNow.AddDays(-2));
        var acceptedSecond = await AddTenant(server, userId, acceptedOn: DateTimeOffset.UtcNow.AddDays(-1));

        await first.AuthManager.RefreshToken(requestedBy: nameof(ASessionEntersTheTenantUsedLast));
        Assert.AreEqual(acceptedFirst, await CurrentTenantId(first), "A session with no tenant didn't enter the one the user accepted first.");

        Assert.IsTrue(await first.AuthManager.SwitchTenant(acceptedSecond, cancellationToken));

        await using var second = server.CreateAppClient();
        await second.AuthManager.SignIn(new() { Email = email, Password = TestAccountUtils.Password }, cancellationToken);
        Assert.AreEqual(acceptedSecond, await CurrentTenantId(second), "A sign-in didn't go back to the tenant the user was in last.");

        // Each session stays in the tenant it is in.
        Assert.IsTrue(await second.AuthManager.SwitchTenant(acceptedFirst, cancellationToken));
        await first.AuthManager.RefreshToken(requestedBy: nameof(ASessionEntersTheTenantUsedLast));
        Assert.AreEqual(acceptedSecond, await CurrentTenantId(first), "Switching on one device moved the other one.");
    }

    private static async Task<Guid> AddTenant(AppTestServer server, Guid userId, DateTimeOffset? acceptedOn)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var name = $"t{Guid.NewGuid():N}";
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = name, Title = name };

        await dbContext.Tenants.AddAsync(tenant);
        await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenant.Id, UserId = userId, AcceptedOn = acceptedOn });
        await dbContext.SaveChangesAsync();

        return tenant.Id;
    }

    private static async Task<Guid?> CurrentTenantId(AppClient client)
    {
        var accessToken = await client.Services.GetRequiredService<IStorageService>().GetItem("access_token");

        return IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetTenantId();
    }
}
