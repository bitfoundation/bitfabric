//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (signalR == true)
using Boilerplate.Server.Api;
//#endif
//#if (module == "Admin")
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
//#endif
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A user group manager gives one user features and quotas of her own, on top of what her user groups give her, and they
/// reach her token at its next refresh. A quota is one number per user, the highest of hers and her groups' wins, and
/// nobody gives what they don't hold themselves. A feature that lets her see something doesn't let her change it.
//#if (multitenant == true)
/// What she is given in one tenant holds only there, except a quota that limits something beyond one tenant.
//#endif
/// </summary>
[TestClass]
public class UserFeaturesAndQuotasTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task UserFeaturesAndQuotas()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);
        await TestAccountUtils.Elevate(adminClient, adminEmail, cancellationToken);

        var users = adminClient.GetController<IUserManagementController>();
        var roles = adminClient.GetController<IRoleManagementController>();

        await using var memberClient = server.CreateAppClient();
        var (memberEmail, memberId) = await TestAccountUtils.CreateAndSignIn(memberClient, cancellationToken);
        //#if (multitenant == true)
        await JoinTheSeededTenant(server, memberClient, memberId);
        //#endif

        // Out of the members group every new account joins, which manages the product catalog.
        await TestAccountUtils.LeaveTheMembersUserGroup(server, memberId, cancellationToken);

        // ---- Given to her, features and a quota reach her token at its next refresh ----
        string[] seeingFeatures = [AppFeatures.Management.Users_View, AppFeatures.AdminPanel.ProductCatalog_View];
        //#if (notification == true || signalR == true)
        seeingFeatures = [.. seeingFeatures, AppFeatures.Management.Notifications_Send];
        //#endif

        await users.AddClaims(memberId, [.. seeingFeatures.Select(Feature), Quota(AppQuotas.MaxPrivilegedSessions, "4")], cancellationToken);

        var claims = await users.GetClaims(memberId, cancellationToken);
        Assert.AreSequenceEqual(seeingFeatures, claims.Claims.Where(c => c.ClaimType == AppClaimTypes.FEATURES).Select(c => c.ClaimValue), SequenceOrder.InAnyOrder);

        var member = await RefreshedPrincipal(memberClient);
        Assert.IsTrue(seeingFeatures.All(member.HasFeature), "A feature given to her is missing from her token.");
        Assert.AreEqual(4, member.GetQuota(AppQuotas.MaxPrivilegedSessions));

        // ---- Seeing is not changing ----
        var membersUsers = memberClient.GetController<IUserManagementController>();
        await membersUsers.GetUsers(cancellationToken);
        await membersUsers.GetUserSessions(adminId, cancellationToken);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersUsers.Delete(adminId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersUsers.RevokeAllUserSessions(adminId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersUsers.GetClaims(adminId, cancellationToken), "Seeing users isn't seeing what they are given.");

        //#if (module == "Admin")
        await memberClient.GetController<IProductController>().Get(cancellationToken);
        await memberClient.GetController<ICategoryController>().Get(cancellationToken);

        foreach (var change in new Func<Task>[]
        {
            () => memberClient.GetController<IProductController>().Create(new() { Name = "Lamp", CategoryId = Guid.NewGuid() }, cancellationToken),
            () => memberClient.GetController<IProductController>().Update(new() { Id = Guid.NewGuid(), Name = "Lamp", CategoryId = Guid.NewGuid() }, cancellationToken),
            () => memberClient.GetController<IProductController>().Delete(Guid.NewGuid(), 0, cancellationToken),
            () => memberClient.GetController<ICategoryController>().Create(new() { Name = "Lighting" }, cancellationToken),
            () => memberClient.GetController<ICategoryController>().Update(new() { Id = Guid.NewGuid(), Name = "Lighting" }, cancellationToken),
            () => memberClient.GetController<ICategoryController>().Delete(Guid.NewGuid(), 0, cancellationToken)
        })
        {
            await Assert.ThrowsExactlyAsync<ForbiddenException>(change, "Seeing the catalog isn't changing it.");
        }
        //#endif

        //#if (notification == true || signalR == true)
        // Notifying user groups opens their list, and nothing else of them.
        var membersRoles = memberClient.GetController<IRoleManagementController>();
        var someRoleId = (await membersRoles.GetRoles(cancellationToken)).Items!.First().Id;
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersRoles.GetClaims(someRoleId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersRoles.GetMembers(someRoleId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersRoles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken));
        //#endif

        // ---- A quota is one number: a second one is refused, a new one replaces it, and her groups' higher one wins ----
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.AddClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, "5")], cancellationToken));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, "0")], cancellationToken), "Below the quota's minimum.");
        //#if (signalR == true)
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.UpdateClaims(memberId, [Quota(AppQuotas.MaxVoiceCallMinutes, "61")], cancellationToken), "Longer than the AI provider's realtime session.");
        //#endif

        await users.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, "2")], cancellationToken);
        Assert.AreSequenceEqual(new[] { "2" }, (await users.GetClaims(memberId, cancellationToken)).Claims.Where(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS).Select(c => c.ClaimValue));

        var groupId = (await roles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken)).Id;
        await roles.AddClaims(groupId, [Quota(AppQuotas.MaxPrivilegedSessions, "6"), Feature(AppFeatures.AdminPanel.Dashboard_View)], cancellationToken);
        await roles.ToggleUserRole(new() { RoleId = groupId, UserId = memberId }, cancellationToken);

        claims = await users.GetClaims(memberId, cancellationToken);
        Assert.Contains(c => c.ClaimType == AppClaimTypes.FEATURES && c.ClaimValue == AppFeatures.AdminPanel.Dashboard_View, claims.GroupClaims, "The user page shows what her groups give her.");

        member = await RefreshedPrincipal(memberClient);
        Assert.AreEqual(6, member.GetQuota(AppQuotas.MaxPrivilegedSessions));
        Assert.IsTrue(member.HasFeature(AppFeatures.AdminPanel.Dashboard_View));

        await users.DeleteClaims(memberId, [Feature(AppFeatures.Management.Users_View)], cancellationToken);
        Assert.IsFalse((await RefreshedPrincipal(memberClient)).HasFeature(AppFeatures.Management.Users_View));

        // ---- Only features and quotas can be given, and a whole request is refused for one that can't ----
        string[][] forbiddenClaims =
        [
            [ClaimTypes.Role, AppRoles.GlobalAdmin],
            [AppClaimTypes.PRIVILEGED_SESSION, "true"],
            [AppClaimTypes.SESSION_ID, Guid.NewGuid().ToString()],
            ["anything-else", "whatever"],
        ];

        foreach (var forbidden in forbiddenClaims)
        {
            var claim = new ClaimDto { ClaimType = forbidden[0], ClaimValue = forbidden[1] };

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => users.AddClaims(memberId, [Feature(AppFeatures.Todo.Todo_Manage_Self), claim], cancellationToken), $"{forbidden[0]} was given.");
            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => users.UpdateClaims(memberId, [claim], cancellationToken), $"{forbidden[0]} was given.");
        }

        Assert.DoesNotContain(c => c.ClaimValue == AppFeatures.Todo.Todo_Manage_Self, (await users.GetClaims(memberId, cancellationToken)).Claims, "A refused request wrote claims.");

        // ---- A user group manager, who sees the users, gives them no more than she holds ----
        var managersGroupId = (await roles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken)).Id;
        await roles.AddClaims(managersGroupId, [Feature(AppFeatures.Management.Roles_Manage), Feature(AppFeatures.Management.Users_View)], cancellationToken);

        await using var managerClient = server.CreateAppClient();
        var (managerEmail, managerId) = await TestAccountUtils.CreateAndSignIn(managerClient, cancellationToken);
        //#if (multitenant == true)
        await JoinTheSeededTenant(server, managerClient, managerId);
        //#endif
        await roles.ToggleUserRole(new() { RoleId = managersGroupId, UserId = managerId }, cancellationToken);
        await RefreshedPrincipal(managerClient);
        await TestAccountUtils.Elevate(managerClient, managerEmail, cancellationToken);

        var managersUsers = managerClient.GetController<IUserManagementController>();
        var defaultPrivilegedSessions = int.Parse((await roles.GetQuotaDefaults(cancellationToken)).Single(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS).ClaimValue!, CultureInfo.InvariantCulture);

        await managersUsers.AddClaims(memberId, [Feature(AppFeatures.Management.Roles_Manage)], cancellationToken);
        //#if (multitenant == true)
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, defaultPrivilegedSessions.ToString(CultureInfo.InvariantCulture))], cancellationToken), "Only global admins set it, even to a number she has herself.");
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        await managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, defaultPrivilegedSessions.ToString(CultureInfo.InvariantCulture))], cancellationToken);
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.AddClaims(memberId, [Feature(AppFeatures.Management.Users_Manage)], cancellationToken), "She gave a feature she doesn't have.");
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, (defaultPrivilegedSessions + 1).ToString(CultureInfo.InvariantCulture))], cancellationToken), "She gave a higher number than her own.");
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, AppQuotas.UNLIMITED.ToString(CultureInfo.InvariantCulture))], cancellationToken));

        // Nor takes away what she couldn't give: a feature she lacks, or a lower number of her own, which brings back the default.
        await users.AddClaims(memberId, [Feature(AppFeatures.Management.Users_Manage)], cancellationToken);
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.DeleteClaims(memberId, [Feature(AppFeatures.Management.Users_Manage)], cancellationToken), "She took away a feature she doesn't have.");

        await users.AddClaims(managerId, [Quota(AppQuotas.MaxPrivilegedSessions, "1")], cancellationToken);
        await RefreshedPrincipal(managerClient);
        await TestAccountUtils.Elevate(managerClient, managerEmail, cancellationToken);
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.DeleteClaims(managerId, [Quota(AppQuotas.MaxPrivilegedSessions, "1")], cancellationToken), "She lifted her own limit back to the default.");

        //#if (multitenant == true)
        // ---- Given in a tenant, a feature holds only there; a number only global admins set holds in all of them ----
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxTenants, "9")], cancellationToken), "Only global admins set it.");

        await users.UpdateClaims(memberId, [Quota(AppQuotas.MaxTenants, "1")], cancellationToken);
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => managersUsers.DeleteClaims(memberId, [Quota(AppQuotas.MaxTenants, "1")], cancellationToken), "Nor take it away.");

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantIds = await dbContext.UserClaims.Where(uc => uc.UserId == memberId).ToDictionaryAsync(uc => $"{uc.ClaimType}={uc.ClaimValue}", uc => uc.TenantId, cancellationToken);

            Assert.AreEqual(TenantConfiguration.FallbackTenantId, tenantIds[$"{AppClaimTypes.FEATURES}={AppFeatures.AdminPanel.ProductCatalog_View}"]);
            Assert.IsNull(tenantIds[$"{AppClaimTypes.MAX_TENANTS}=1"]);
            Assert.IsNull(tenantIds[$"{AppClaimTypes.MAX_PRIVILEGED_SESSIONS}=2"]);
        }

        await RefreshedPrincipal(memberClient);
        await TestAccountUtils.Elevate(memberClient, memberEmail, cancellationToken);
        var membersTenants = memberClient.GetController<ITenantController>();

        var ownTenant = await membersTenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await memberClient.AuthManager.SwitchTenant(ownTenant.Id, cancellationToken));

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => membersTenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken),
            "The limit set while she was in another tenant didn't hold in her own.");
        Assert.AreEqual(2, (await RefreshedPrincipal(memberClient)).GetQuota(AppQuotas.MaxPrivilegedSessions), "Her own number of devices didn't follow her into her own tenant.");

        Assert.AreEqual(AppQuotas.UNLIMITED, (await RefreshedPrincipal(adminClient)).GetQuota(AppQuotas.MaxTenants), "Global admins create tenants, on the All tenants page too, with no limit.");
        //#endif
    }

    /// <summary>
    /// The admin groups hold every quota at its highest by their name, with no number stored for them: a global admin's own
    /// quotas are the highest.
    //#if (multitenant == true)
    /// The admin of a tenant she has just created holds the app's default of each like anyone else, and gives nobody another
    /// number: only global admins set them.
    //#endif
    /// </summary>
    [TestMethod]
    public async Task AdminGroupsHoldEveryQuotaAtItsHighest()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        //#if (signalR == true)
        var maxVoiceCallMinutes = server.ApiApp.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerApiSettings>>().Value.MaxVoiceCallMinutes;
        //#endif

        await using var adminClient = server.CreateAppClient();
        var (_, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);

        var globalAdmin = await RefreshedPrincipal(adminClient);
        Assert.AreEqual(AppQuotas.UNLIMITED, globalAdmin.GetQuota(AppQuotas.MaxPrivilegedSessions));
        //#if (signalR == true)
        Assert.AreEqual(maxVoiceCallMinutes, globalAdmin.GetQuota(AppQuotas.MaxVoiceCallMinutes), "A quota that takes no -1 is held at its ceiling.");
        //#endif
        //#if (multitenant == true)
        Assert.AreEqual(AppQuotas.UNLIMITED, globalAdmin.GetQuota(AppQuotas.MaxTenants));

        // ---- The admin of a tenant she has just created ----
        await using var tenantAdminClient = server.CreateAppClient();
        var (tenantAdminEmail, tenantAdminId) = await TestAccountUtils.CreateAndSignIn(tenantAdminClient, cancellationToken);
        await TestAccountUtils.Elevate(tenantAdminClient, tenantAdminEmail, cancellationToken);

        var ownTenant = await tenantAdminClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await tenantAdminClient.AuthManager.SwitchTenant(ownTenant.Id, cancellationToken));

        var tenantAdmin = await RefreshedPrincipal(tenantAdminClient);
        var defaultPrivilegedSessions = int.Parse((await tenantAdminClient.GetController<IRoleManagementController>().GetQuotaDefaults(cancellationToken)).Single(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS).ClaimValue!, CultureInfo.InvariantCulture);
        Assert.AreEqual(defaultPrivilegedSessions, tenantAdmin.GetQuota(AppQuotas.MaxPrivilegedSessions));
        //#if (signalR == true)
        Assert.IsNull(tenantAdmin.GetQuota(AppQuotas.MaxVoiceCallMinutes));
        //#endif
        Assert.IsNull(tenantAdmin.GetQuota(AppQuotas.MaxTenants));

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await TestAccountUtils.CreateAndSignIn(memberClient, cancellationToken);
        await JoinTenant(server, memberClient, memberId, ownTenant.Id);

        var tenantAdminsUsers = tenantAdminClient.GetController<IUserManagementController>();
        var tenantAdminsRoles = tenantAdminClient.GetController<IRoleManagementController>();
        var groupId = (await tenantAdminsRoles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken)).Id;

        foreach (var quota in AppQuotas.All)
        {
            foreach (var userId in new[] { memberId, tenantAdminId })
            {
                await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => tenantAdminsUsers.AddClaims(userId, [Quota(quota, "1")], cancellationToken), $"A tenant admin set {quota.Name}.");
            }

            await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => tenantAdminsRoles.AddClaims(groupId, [Quota(quota, "1")], cancellationToken), $"A tenant admin set {quota.Name} for a user group.");
        }

        Assert.DoesNotContain(c => AppQuotas.Find(c.ClaimType) is not null, (await tenantAdminsUsers.GetClaims(tenantAdminId, cancellationToken)).GroupClaims, "The Users page shows a quota her admin group doesn't hold.");
        //#endif
    }

    private static ClaimDto Feature(string feature) => new() { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature };

    private static ClaimDto Quota(AppQuota quota, string value) => new() { ClaimType = quota.ClaimType, ClaimValue = value };

    private static async Task<ClaimsPrincipal> RefreshedPrincipal(AppClient client)
    {
        var accessToken = await client.AuthManager.RefreshToken(requestedBy: nameof(UserFeaturesAndQuotasTests));

        return IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false);
    }

    //#if (multitenant == true)
    private Task JoinTheSeededTenant(AppTestServer server, AppClient client, Guid userId) => JoinTenant(server, client, userId, TenantConfiguration.FallbackTenantId);

    private async Task JoinTenant(AppTestServer server, AppClient client, Guid userId, Guid tenantId)
    {
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.TenantMemberships.AddAsync(new() { TenantId = tenantId, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenantId, TestContext.CancellationToken));
    }
    //#endif
}
