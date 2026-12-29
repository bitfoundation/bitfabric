//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// A global admin enters any tenant, a member of it or not. Once that right is taken away, neither the refresh token they
/// still hold nor the tenant they are in gives it back: they go to a tenant of their own, or to none. Someone asking for a
/// tenant that is closed, or that removed them meanwhile, is told so and stays signed in where they are.
/// </summary>
[TestClass]
public class ARefreshAsksForTheRightsOfNowTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AFormerGlobalAdmin_Should_EnterNoTenantWithTheTokenTheyStillHold()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var foreignTenant = await AddTenant(server);
        var disabledIn = await AddTenant(server, userId, acceptedOn: DateTimeOffset.UtcNow, disabledOn: DateTimeOffset.UtcNow);

        string heldToken;
        await using (await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken))
        {
            heldToken = await StoredToken(client, "refresh_token");
        }

        foreach (var (tenantId, name) in new[] { (foreignTenant, "a tenant they were never in"), (disabledIn, "a tenant that disabled them") })
        {
            var refused = await Assert.ThrowsAsync<KnownException>(() => Refresh(client, heldToken, tenantId), $"The token let a former global admin into {name}.");
            Assert.IsInstanceOfType<BadRequestException>(refused, name);
        }
    }

    [TestMethod]
    public async Task AFormerGlobalAdmin_Should_LeaveATenantTheyWereNeverAMemberOf()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        await using (await TestAccountUtils.MakeGlobalAdmin(client, userId, cancellationToken))
        {
            await client.AuthManager.RefreshToken(requestedBy: nameof(ARefreshAsksForTheRightsOfNowTests));
            Assert.AreEqual(TenantConfiguration.FallbackTenantId, await CurrentTenantId(client), "The control: a global admin stays in a tenant they are no member of.");
        }

        Assert.IsFalse(string.IsNullOrWhiteSpace(await client.AuthManager.RefreshToken(requestedBy: nameof(ARefreshAsksForTheRightsOfNowTests))), "Losing the role signed them out.");
        Assert.IsNull(await CurrentTenantId(client), "A former global admin is still in a tenant they were never a member of.");

        var ownTenant = await AddTenant(server, userId, acceptedOn: DateTimeOffset.UtcNow);
        await client.AuthManager.RefreshToken(requestedBy: nameof(ARefreshAsksForTheRightsOfNowTests));
        Assert.AreEqual(ownTenant, await CurrentTenantId(client));
    }

    [TestMethod]
    public async Task AskingForATenantThatIsClosedOrLeft_Should_KeepTheSessionWhereItIs()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        var ownTenant = await AddTenant(server, userId, acceptedOn: DateTimeOffset.UtcNow);
        var closed = await AddTenant(server, userId, acceptedOn: DateTimeOffset.UtcNow, isActive: false);
        var left = await AddTenant(server);

        Assert.IsTrue(await client.AuthManager.SwitchTenant(ownTenant, cancellationToken));

        foreach (var (tenantId, name) in new[] { (closed, "a closed tenant"), (left, "a tenant that removed them") })
        {
            var refused = await Assert.ThrowsAsync<KnownException>(async () => await Refresh(client, await StoredToken(client, "refresh_token"), tenantId), name);

            await using (var scope = server.ApiApp.Services.CreateAsyncScope())
            {
                Assert.AreEqual(1, await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.CountAsync(session => session.UserId == userId, cancellationToken),
                    $"Asking for {name} signed them out of the tenant they are in, with \"{refused.Message}\".");
            }

            Assert.IsInstanceOfType<BadRequestException>(refused, name);
            Assert.AreEqual(AppStrings.TenantCouldNotBeFound, refused.Message);
        }

        await client.AuthManager.RefreshToken(requestedBy: nameof(ARefreshAsksForTheRightsOfNowTests));
        Assert.AreEqual(ownTenant, await CurrentTenantId(client));
    }

    private async Task<TokenResponseDto> Refresh(AppClient client, string refreshToken, Guid requestedTenantId)
    {
        return await client.GetController<IIdentityController>().Refresh(new() { RefreshToken = refreshToken, RequestedTenantId = requestedTenantId }, TestContext.CancellationToken);
    }

    private static async Task<Guid> AddTenant(AppTestServer server, Guid? userId = null, DateTimeOffset? acceptedOn = null, DateTimeOffset? disabledOn = null, bool isActive = true)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var name = $"t{Guid.NewGuid():N}";
        var tenant = new Tenant { Id = Guid.NewGuid(), Name = name, Title = name, IsActive = isActive };

        await dbContext.Tenants.AddAsync(tenant);

        if (userId is not null)
        {
            await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenant.Id, UserId = userId.Value, AcceptedOn = acceptedOn, DisabledOn = disabledOn });
        }

        await dbContext.SaveChangesAsync();

        return tenant.Id;
    }

    private static async Task<string> StoredToken(AppClient client, string name) => (await client.Services.GetRequiredService<IStorageService>().GetItem(name))!;

    private static async Task<Guid?> CurrentTenantId(AppClient client) => IAuthTokenProvider.ParseAccessToken(await StoredToken(client, "access_token"), validateExpiry: false).GetTenantId();
}
