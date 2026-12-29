using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>A tenant always keeps an admin who can act, and someone who leaves it takes none of their rights there along.</summary>
[TestClass]
public class ATenantKeepsAnAdminTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AnAdminWhoLeftComesBackAsAMember()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, _) = await CreateTenant(ownerClient);
        await using var adminClient = server.CreateAppClient();
        var adminId = await Join(adminClient, ownerClient, tenantId, AppRoles.TenantAdmin);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserClaims.AddAsync(new() { UserId = adminId, TenantId = tenantId, ClaimType = AppClaimTypes.FEATURES, ClaimValue = AppFeatures.Management.Users_Manage }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        var users = adminClient.GetController<IUserManagementController>();
        await users.GetUsers(TestContext.CancellationToken);

        await adminClient.GetController<IUserController>().LeaveTenant(tenantId, TestContext.CancellationToken);
        Assert.IsTrue(await adminClient.AuthManager.SwitchTenant(tenantId, TestContext.CancellationToken));

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => users.GetUsers(TestContext.CancellationToken), "An admin who left came back as an admin.");

        await using var readScope = server.ApiApp.Services.CreateAsyncScope();
        var database = readScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.AreSequenceEqual(new[] { AppRoles.Members }, await database.UserRoles.Where(ur => ur.UserId == adminId && ur.TenantId == tenantId).Select(ur => ur.Role!.Name).ToArrayAsync(TestContext.CancellationToken));
        Assert.IsFalse(await database.UserClaims.AnyAsync(uc => uc.UserId == adminId && uc.TenantId == tenantId, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task TheLastAdminStaysUntilAnotherIsAppointed()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, ownerId) = await CreateTenant(ownerClient);
        var adminRoleId = await RoleId(server, tenantId, AppRoles.TenantAdmin);

        // Someone who manages the users without being an admin.
        await using var managerClient = server.CreateAppClient();
        _ = await Join(managerClient, ownerClient, tenantId, AppRoles.Members, AppFeatures.Management.Users_Manage);

        var ownersRoles = ownerClient.GetController<IRoleManagementController>();
        var managersUsers = managerClient.GetController<IUserManagementController>();

        async Task AssertTheOwnerStays()
        {
            Func<Task>[] ways =
            [
                () => ownerClient.GetController<IUserController>().LeaveTenant(tenantId, TestContext.CancellationToken),
                () => ownersRoles.ToggleUserRole(new() { UserId = ownerId, RoleId = adminRoleId }, TestContext.CancellationToken),
                () => ownersRoles.RemoveAllUsersFromRole(adminRoleId, TestContext.CancellationToken),
                () => managersUsers.Disable(ownerId, TestContext.CancellationToken),
                () => managersUsers.Delete(ownerId, TestContext.CancellationToken)
            ];

            foreach (var way in ways)
            {
                Assert.AreEqual(AppStrings.TenantNeedsAnAdminErrorMessage, (await Assert.ThrowsExactlyAsync<BadRequestException>(way)).Message);
            }
        }

        await AssertTheOwnerStays();

        // An admin who is disabled can't take over, nor can one who hasn't accepted the invitation.
        await using var secondClient = server.CreateAppClient();
        var secondId = await Join(secondClient, ownerClient, tenantId, AppRoles.TenantAdmin);
        await ownerClient.GetController<IUserManagementController>().Disable(secondId, TestContext.CancellationToken);
        await AssertTheOwnerStays();
        await ownerClient.GetController<IUserManagementController>().Enable(secondId, TestContext.CancellationToken);
        await SetAcceptedOn(server, tenantId, secondId, null);
        await AssertTheOwnerStays();
        await SetAcceptedOn(server, tenantId, secondId, DateTimeOffset.UtcNow);

        await ownerClient.GetController<IUserController>().LeaveTenant(tenantId, TestContext.CancellationToken);

        // The second admin is the last one now, and a global admin still takes them out.
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => managersUsers.Disable(secondId, TestContext.CancellationToken));

        await using var globalAdminClient = server.CreateAppClient();
        var (globalAdminEmail, globalAdminId) = await TestAccountUtils.CreateAndSignIn(globalAdminClient, TestContext.CancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(globalAdminClient, globalAdminId, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(globalAdminClient, globalAdminEmail, TestContext.CancellationToken);
        await globalAdminClient.GetController<IRoleManagementController>().ToggleUserRole(new() { UserId = secondId, RoleId = adminRoleId }, TestContext.CancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserRoles.AnyAsync(ur => ur.RoleId == adminRoleId, TestContext.CancellationToken));
    }

    /// <summary>Both requests count two admins before either saves.</summary>
    [TestMethod]
    public async Task OfTwoAdminsWhoGoAtTheSameMomentOneStays()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, ownerId) = await CreateTenant(ownerClient);
        await using var adminClient = server.CreateAppClient();
        var adminId = await Join(adminClient, ownerClient, tenantId, AppRoles.TenantAdmin);

        await using var firstScope = server.ApiApp.Services.CreateAsyncScope();
        await using var secondScope = server.ApiApp.Services.CreateAsyncScope();
        var first = await TakeOut(firstScope, ownerId);
        var second = await TakeOut(secondScope, adminId);

        await first.SaveChangesAsync(TestContext.CancellationToken);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => second.SaveChangesAsync(TestContext.CancellationToken));

        async Task<AppDbContext> TakeOut(AsyncServiceScope scope, Guid userId)
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.EnsureTenantKeepsAnAdmin(tenantId, userId, new(), TestContext.CancellationToken);
            dbContext.UserRoles.RemoveRange(await dbContext.UserRoles.Where(ur => ur.UserId == userId && ur.TenantId == tenantId).ToListAsync(TestContext.CancellationToken));
            return dbContext;
        }
    }

    /// <summary>A new user who creates a tenant, which makes them its admin, and is in it with a verified session.</summary>
    private async Task<(Guid TenantId, Guid OwnerId)> CreateTenant(AppClient client)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(client, email, TestContext.CancellationToken);

        var tenant = await client.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, TestContext.CancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenant.Id, TestContext.CancellationToken));

        return (tenant.Id, userId);
    }

    /// <summary>A new user who was invited, is given a user group and maybe a feature, and is in the tenant with a verified session.</summary>
    private async Task<Guid> Join(AppClient client, AppClient ownerClient, Guid tenantId, string role, string? feature = null)
    {
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);
        await ownerClient.GetController<ITenantController>().InviteUser(new() { Email = email }, TestContext.CancellationToken);

        await using (var scope = client.Server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (role is not AppRoles.Members)
                await dbContext.UserRoles.AddAsync(new() { UserId = userId, RoleId = await RoleId(client.Server, tenantId, role), TenantId = tenantId }, TestContext.CancellationToken);

            if (feature is not null)
                await dbContext.UserClaims.AddAsync(new() { UserId = userId, TenantId = tenantId, ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature }, TestContext.CancellationToken);

            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenantId, TestContext.CancellationToken));
        await TestAccountUtils.Elevate(client, email, TestContext.CancellationToken);

        return userId;
    }

    private async Task<Guid> RoleId(AppTestServer server, Guid tenantId, string name)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Roles.Where(role => role.TenantId == tenantId && role.Name == name).Select(role => role.Id).SingleAsync(TestContext.CancellationToken);
    }

    private async Task SetAcceptedOn(AppTestServer server, Guid tenantId, Guid userId, DateTimeOffset? acceptedOn)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().TenantMemberships.Where(tm => tm.TenantId == tenantId && tm.UserId == userId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(tm => tm.AcceptedOn, acceptedOn), TestContext.CancellationToken);
    }
}
