//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// An admin edits a role's features and its limit of privileged devices from the roles page, and what is stored is what
/// she saved. Nobody can empty the global admin role, which nothing could undo, and nobody who manages roles can grant a
/// claim the roles page doesn't set, or join a role with features she doesn't have herself.
/// </summary>
[TestClass]
public class RolesCanBeManagedNotEscalatedTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task RolesCanBeManagedNotEscalated()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        var roles = adminClient.GetController<IRoleManagementController>();

        // The limit of privileged devices is one number: saving a new one, higher or lower, replaces it, and removing it
        // lets the role fall back to the app's default.
        var limitedRoleId = await CreateRole(roles);
        await roles.AddClaims(limitedRoleId, [PrivilegedDevices("3")], cancellationToken);

        await roles.UpdateClaims(limitedRoleId, [PrivilegedDevices("5")], cancellationToken);
        Assert.AreSequenceEqual(new[] { "5" }, await ReadClaimValues(server, limitedRoleId, AppClaimTypes.MAX_PRIVILEGED_SESSIONS));

        await roles.UpdateClaims(limitedRoleId, [PrivilegedDevices("2")], cancellationToken);
        Assert.AreSequenceEqual(new[] { "2" }, await ReadClaimValues(server, limitedRoleId, AppClaimTypes.MAX_PRIVILEGED_SESSIONS), "Lowering the limit didn't take.");

        await roles.DeleteClaims(limitedRoleId, [PrivilegedDevices("2")], cancellationToken);
        Assert.IsEmpty(await ReadClaimValues(server, limitedRoleId, AppClaimTypes.MAX_PRIVILEGED_SESSIONS));

        // A name that is taken is refused with a sentence that names it.
        var takenName = $"ops-{Guid.NewGuid():N}";
        await roles.Create(new() { Id = Guid.CreateVersion7(), Name = takenName }, cancellationToken);
        var refusal = await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => roles.Create(new() { Id = Guid.CreateVersion7(), Name = takenName }, cancellationToken));
        Assert.Contains(takenName, refusal.Message, "The admin isn't told what was refused.");

        // Changing one of a role's features leaves its others in place.
        var featuresRoleId = await CreateRole(roles, AppFeatures.AdminPanel.Dashboard_View, AppFeatures.Todo.Todo_Manage_Self);
        await roles.UpdateClaims(featuresRoleId, [Feature(AppFeatures.AdminPanel.Dashboard_View)], cancellationToken);
        Assert.AreSequenceEqual(new[] { AppFeatures.AdminPanel.Dashboard_View, AppFeatures.Todo.Todo_Manage_Self }, await ReadClaimValues(server, featuresRoleId, AppClaimTypes.FEATURES), SequenceOrder.InAnyOrder);

        // The global admin role can't be emptied with one click, while any other role can.
        var globalAdminRoleId = await ReadRoleId(server, AppRoles.GlobalAdmin);
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => roles.RemoveAllUsersFromRole(globalAdminRoleId, cancellationToken));
        Assert.IsTrue(await IsInRole(server, adminId, globalAdminRoleId), "A refused call removed global admins.");

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);
        await roles.SetUserRole(new() { RoleId = featuresRoleId, UserId = memberId, IsInRole = true }, cancellationToken);
        await roles.RemoveAllUsersFromRole(featuresRoleId, cancellationToken);
        Assert.IsFalse(await IsInRole(server, memberId, featuresRoleId));

        // Only the two claim types the roles page sets can be granted, by add or by update, even by a global admin: a role
        // claim, a session's own claims, anything else would let a role manager make herself whatever she likes. One such
        // claim refuses the whole request, so a harmless feature can't carry it in.
        string[][] forbiddenClaims =
        [
            [ClaimTypes.Role, AppRoles.GlobalAdmin],
            [ClaimTypes.Role, "t-admin"],
            [AppClaimTypes.PRIVILEGED_SESSION, "true"],
            [AppClaimTypes.ELEVATED_SESSION, "99999999999"],
            [AppClaimTypes.SESSION_ID, Guid.NewGuid().ToString()],
            ["anything-else", "whatever"],
        ];

        var escalationRoleId = await CreateRole(roles);

        foreach (var forbidden in forbiddenClaims)
        {
            var claim = new ClaimDto { ClaimType = forbidden[0], ClaimValue = forbidden[1] };

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => roles.AddClaims(escalationRoleId, [claim], cancellationToken), $"{forbidden[0]} was granted.");
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => roles.UpdateClaims(escalationRoleId, [claim], cancellationToken), $"{forbidden[0]} was granted.");
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => roles.AddClaims(escalationRoleId, [Feature(AppFeatures.AdminPanel.Dashboard_View), claim], cancellationToken), $"{forbidden[0]} was granted along with a feature.");
        }

        Assert.AreEqual(0, await CountClaims(server, escalationRoleId), "A refused request wrote claims.");

        // Someone trusted to manage roles can join a role with features she has, but not one with features she lacks.
        var managersRoleId = await CreateRole(roles, AppFeatures.Management.Roles_Manage);
        var leanerRoleId = await CreateRole(roles, AppFeatures.Management.Roles_Manage);
        var richerRoleId = await CreateRole(roles, AppFeatures.Management.Users_Manage);

        await using var managerClient = server.CreateAppClient();
        var (managerEmail, managerId) = await TestAccountUtils.CreateAndSignIn(managerClient, cancellationToken);

        //#if (multitenant == true)
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.TenantMemberships.AddAsync(new() { TenantId = TenantConfiguration.FallbackTenantId, UserId = managerId, AcceptedOn = DateTimeOffset.UtcNow }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        //#endif

        await roles.SetUserRole(new() { UserId = managerId, RoleId = managersRoleId, IsInRole = true }, cancellationToken);

        //#if (multitenant == true)
        Assert.IsTrue(await managerClient.AuthManager.SwitchTenant(TenantConfiguration.FallbackTenantId, cancellationToken));
        //#endif

        await TestAccountUtils.Elevate(managerClient, managerEmail, cancellationToken);
        var managersRoles = managerClient.GetController<IRoleManagementController>();

        await managersRoles.SetUserRole(new() { UserId = managerId, RoleId = leanerRoleId, IsInRole = true }, cancellationToken);
        Assert.IsTrue(await IsInRole(server, managerId, leanerRoleId));

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersRoles.SetUserRole(new() { UserId = managerId, RoleId = richerRoleId, IsInRole = true }, cancellationToken));
        Assert.IsFalse(await IsInRole(server, managerId, richerRoleId));

        //#if (multitenant == true)
        // The tenant admin role holds no feature rows, and the features its name implies count too.
        Guid tenantAdminRoleId;
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            tenantAdminRoleId = await scope.ServiceProvider.GetRequiredService<AppDbContext>().Roles.IgnoreQueryFilters()
                .Where(role => role.Name == AppRoles.TenantAdmin && role.TenantId == TenantConfiguration.FallbackTenantId)
                .Select(role => role.Id)
                .SingleAsync(cancellationToken);
        }

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersRoles.SetUserRole(new() { UserId = managerId, RoleId = tenantAdminRoleId, IsInRole = true }, cancellationToken));
        Assert.IsFalse(await IsInRole(server, managerId, tenantAdminRoleId));
        //#endif

        // Taken out of her groups, she can't give anything any more, to herself or to a group, though her token goes on
        // naming her features for minutes.
        await roles.SetUserRole(new() { UserId = managerId, RoleId = managersRoleId, IsInRole = false }, cancellationToken);
        await roles.SetUserRole(new() { UserId = managerId, RoleId = leanerRoleId, IsInRole = false }, cancellationToken);

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersRoles.SetUserRole(new() { UserId = managerId, RoleId = managersRoleId, IsInRole = true }, cancellationToken));
        Assert.IsFalse(await IsInRole(server, managerId, managersRoleId));
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersRoles.AddClaims(escalationRoleId, [Feature(AppFeatures.Management.Roles_Manage)], cancellationToken));
    }

    private static ClaimDto PrivilegedDevices(string value) => new() { ClaimType = AppClaimTypes.MAX_PRIVILEGED_SESSIONS, ClaimValue = value };

    private static ClaimDto Feature(string feature) => new() { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature };

    private async Task<Guid> CreateRole(IRoleManagementController roles, params string[] features)
    {
        var role = await roles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, TestContext.CancellationToken);

        if (features.Length > 0)
        {
            await roles.AddClaims(role.Id, [.. features.Select(Feature)], TestContext.CancellationToken);
        }

        return role.Id;
    }

    private async Task<Guid> ReadRoleId(AppTestServer server, string roleName)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().Roles.IgnoreQueryFilters()
            .Where(role => role.Name == roleName)
            .Select(role => role.Id)
            .FirstAsync(TestContext.CancellationToken);
    }

    private async Task<bool> IsInRole(AppTestServer server, Guid userId, Guid roleId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserRoles.IgnoreQueryFilters().AnyAsync(ur => ur.UserId == userId && ur.RoleId == roleId, TestContext.CancellationToken);
    }

    private async Task<string[]> ReadClaimValues(AppTestServer server, Guid roleId, string claimType)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RoleClaims.IgnoreQueryFilters()
            .Where(rc => rc.RoleId == roleId && rc.ClaimType == claimType)
            .Select(rc => rc.ClaimValue!)
            .ToArrayAsync(TestContext.CancellationToken);
    }

    private async Task<int> CountClaims(AppTestServer server, Guid roleId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().RoleClaims.IgnoreQueryFilters().CountAsync(rc => rc.RoleId == roleId, TestContext.CancellationToken);
    }
}
