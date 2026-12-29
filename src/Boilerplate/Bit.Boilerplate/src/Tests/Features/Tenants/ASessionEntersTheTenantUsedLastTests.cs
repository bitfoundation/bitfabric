//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// A sign-in enters the tenant the user was in last, or the one they accepted first when they were in none yet. A session
/// that started before the user had a tenant enters theirs at its next refresh, while an invitation nobody accepted yet
/// gives it none. Choosing a tenant that was closed or left meanwhile keeps the session where it is.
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

        var closed = await AddTenant(server, userId, acceptedOn: DateTimeOffset.UtcNow, isActive: false);
        var notTheirs = await AddTenant(server, (await TestAccountUtils.CreateAndSignIn(second, cancellationToken)).userId, acceptedOn: DateTimeOffset.UtcNow);

        foreach (var tenantId in new[] { closed, notTheirs })
        {
            var refreshToken = await first.Services.GetRequiredService<IStorageService>().GetItem("refresh_token");
            var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => first.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken, RequestedTenantId = tenantId }, cancellationToken));
            Assert.AreEqual(AppStrings.TenantCouldNotBeFound, refused.Message);

            Assert.IsNotNull(await first.AuthManager.RefreshToken(requestedBy: nameof(ASessionEntersTheTenantUsedLast)), "The refused switch ended the session.");
            Assert.AreEqual(acceptedSecond, await CurrentTenantId(first));
        }
    }

    private static async Task<Guid> AddTenant(AppTestServer server, Guid userId, DateTimeOffset? acceptedOn, bool isActive = true)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var name = $"t{Guid.NewGuid():N}";
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = name, Title = name, IsActive = isActive };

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
