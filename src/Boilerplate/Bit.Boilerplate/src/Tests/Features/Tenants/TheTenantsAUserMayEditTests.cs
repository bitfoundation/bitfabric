using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// The list of a user's tenants offers Edit on the ones they may change, whichever tenant they are in while they look:
/// as its admin, by a feature the tenant gave them or their user group there, or as a global admin.
/// </summary>
[TestClass]
public class TheTenantsAUserMayEditTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task EachTenantSaysWhetherTheUserMayEditIt()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (ownerEmail, _) = await TestAccountUtils.CreateAndSignIn(ownerClient, cancellationToken);
        await TestAccountUtils.Elevate(ownerClient, ownerEmail, cancellationToken);
        var shop = await ownerClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);

        await using var userClient = server.CreateAppClient();
        var (userEmail, userId) = await TestAccountUtils.CreateAndSignIn(userClient, cancellationToken);
        await TestAccountUtils.Elevate(userClient, userEmail, cancellationToken);
        var own = await userClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await userClient.AuthManager.SwitchTenant(own.Id, cancellationToken));

        // ---- A member of the shop, whose Members user group manages nothing ----
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var members = await dbContext.Roles.SingleAsync(role => role.TenantId == shop.Id && role.Name == AppRoles.Members, cancellationToken);
            await dbContext.UserRoles.AddAsync(new() { UserId = userId, RoleId = members.Id, TenantId = shop.Id }, cancellationToken);
            await dbContext.TenantMemberships.AddAsync(new() { UserId = userId, TenantId = shop.Id, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        Assert.AreEqual((true, false), await MayEdit(userClient), "Being the admin of one tenant opened another's.");

        // ---- Given the settings of the shop alone, and by their user group there ----
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserClaims.AddAsync(new() { UserId = userId, TenantId = shop.Id, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Management.AppSettings_Manage }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        Assert.AreEqual((true, true), await MayEdit(userClient));

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserClaims.Where(claim => claim.UserId == userId && claim.TenantId == shop.Id).ExecuteDeleteAsync(cancellationToken);
            var members = await dbContext.Roles.SingleAsync(role => role.TenantId == shop.Id && role.Name == AppRoles.Members, cancellationToken);
            await dbContext.RoleClaims.AddAsync(new() { RoleId = members.Id, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Management.Tenant_Manage }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        Assert.AreEqual((true, true), await MayEdit(userClient));

        // ---- A global admin may edit a tenant they never joined ----
        await using var adminClient = server.CreateAppClient();
        var (_, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        Assert.AreEqual((true, true), await MayEdit(adminClient));

        async Task<(bool Own, bool Shop)> MayEdit(AppClient client)
        {
            var tenants = await client.GetController<IUserController>().GetTenants(cancellationToken);

            return (tenants.Single(tenant => tenant.Id == own.Id).CanCurrentUserEdit, tenants.Single(tenant => tenant.Id == shop.Id).CanCurrentUserEdit);
        }
    }
}
