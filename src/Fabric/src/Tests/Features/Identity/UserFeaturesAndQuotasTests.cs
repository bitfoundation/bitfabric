using Bit.Fabric.Server.Api;
using Bit.Fabric.Server.Api.Features.Licensing;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Features.Tenants;

namespace Bit.Fabric.Tests.Features.Identity;

/// <summary>
/// A user group manager gives one user features and quotas of her own, on top of what her user groups give her, and they
/// reach her token at its next refresh. A quota is one number per user, the highest of hers and her groups' wins, and
/// nobody gives what they don't hold themselves. A feature that lets her see something doesn't let her change it.
/// What she is given in one team holds only there, except a quota that limits something beyond one team, such as her free licenses.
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
        Assert.IsFalse((await users.GetClaims(memberId, cancellationToken)).IsInTenant, "Nothing given here would reach her before she joins.");
        await JoinTheSeededTenant(server, memberClient, memberId);

        // ---- Given to her, features and a quota reach her token at its next refresh ----
        string[] seeingFeatures = [AppFeatures.Management.Users_View, AppFeatures.Management.Notifications_Send];

        await users.AddClaims(memberId, [.. seeingFeatures.Select(Feature), Quota(AppQuotas.MaxPrivilegedSessions, "4")], cancellationToken);

        var claims = await users.GetClaims(memberId, cancellationToken);
        Assert.IsTrue(claims.IsInTenant);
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

        // Notifying user groups opens their list, and nothing else of them.
        var membersRoles = memberClient.GetController<IRoleManagementController>();
        var someRoleId = (await membersRoles.GetRoles(cancellationToken)).Items!.First().Id;
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersRoles.GetClaims(someRoleId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersRoles.GetMembers(someRoleId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => membersRoles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken));

        // ---- A quota is one number: a second one is refused, a new one replaces it, and her groups' higher one wins ----
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.AddClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, "5")], cancellationToken));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, "0")], cancellationToken), "Below the quota's minimum.");
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => users.UpdateClaims(memberId, [Quota(AppQuotas.MaxVoiceCallMinutes, "61")], cancellationToken), "Longer than the AI provider's realtime session.");

        await users.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, "2")], cancellationToken);
        Assert.AreSequenceEqual(new[] { "2" }, (await users.GetClaims(memberId, cancellationToken)).Claims.Where(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS).Select(c => c.ClaimValue));

        var groupId = (await roles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken)).Id;
        await roles.AddClaims(groupId, [Quota(AppQuotas.MaxPrivilegedSessions, "6"), Feature(AppFeatures.Management.Audit_View)], cancellationToken);
        await roles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = true }, cancellationToken);

        claims = await users.GetClaims(memberId, cancellationToken);
        Assert.Contains(c => c.ClaimType == AppClaimTypes.FEATURES && c.ClaimValue == AppFeatures.Management.Audit_View, claims.GroupClaims, "The user page shows what her groups give her.");
        Assert.Contains(group => group.Id == groupId, claims.Groups, "The user page shows the groups she is in.");

        member = await RefreshedPrincipal(memberClient);
        Assert.AreEqual(6, member.GetQuota(AppQuotas.MaxPrivilegedSessions));
        Assert.IsTrue(member.HasFeature(AppFeatures.Management.Audit_View));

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

            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => users.AddClaims(memberId, [Feature(AppFeatures.Management.Audit_View), claim], cancellationToken), $"{forbidden[0]} was given.");
            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => users.UpdateClaims(memberId, [claim], cancellationToken), $"{forbidden[0]} was given.");
        }

        Assert.DoesNotContain(c => c.ClaimValue == AppFeatures.Management.Audit_View, (await users.GetClaims(memberId, cancellationToken)).Claims, "A refused request wrote claims.");

        // ---- A user group manager, who sees the users, gives them no more than she holds ----
        var managersGroupId = (await roles.Create(new() { Id = Guid.CreateVersion7(), Name = $"ops-{Guid.NewGuid():N}" }, cancellationToken)).Id;
        await roles.AddClaims(managersGroupId, [Feature(AppFeatures.Management.Roles_Manage), Feature(AppFeatures.Management.Users_View)], cancellationToken);

        await using var managerClient = server.CreateAppClient();
        var (managerEmail, managerId) = await TestAccountUtils.CreateAndSignIn(managerClient, cancellationToken);
        await JoinTheSeededTenant(server, managerClient, managerId);
        await roles.SetUserRole(new() { RoleId = managersGroupId, UserId = managerId, IsInRole = true }, cancellationToken);
        await RefreshedPrincipal(managerClient);
        await TestAccountUtils.Elevate(managerClient, managerEmail, cancellationToken);

        var managersUsers = managerClient.GetController<IUserManagementController>();
        var defaultPrivilegedSessions = int.Parse((await roles.GetQuotaDefaults(cancellationToken)).Single(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS).ClaimValue!, CultureInfo.InvariantCulture);

        await managersUsers.AddClaims(memberId, [Feature(AppFeatures.Management.Roles_Manage)], cancellationToken);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, defaultPrivilegedSessions.ToString(CultureInfo.InvariantCulture))], cancellationToken), "Only global admins set it, even to a number she has herself.");

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.AddClaims(memberId, [Feature(AppFeatures.Management.Users_Manage)], cancellationToken), "She gave a feature she doesn't have.");
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, (defaultPrivilegedSessions + 1).ToString(CultureInfo.InvariantCulture))], cancellationToken), "She gave a higher number than her own.");
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxPrivilegedSessions, AppQuotas.UNLIMITED.ToString(CultureInfo.InvariantCulture))], cancellationToken));

        // Nor takes away what she couldn't give: a feature she lacks, or a lower number of her own, which brings back the default.
        await users.AddClaims(memberId, [Feature(AppFeatures.Management.Users_Manage)], cancellationToken);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.DeleteClaims(memberId, [Feature(AppFeatures.Management.Users_Manage)], cancellationToken), "She took away a feature she doesn't have.");

        await users.AddClaims(managerId, [Quota(AppQuotas.MaxPrivilegedSessions, "1")], cancellationToken);
        await RefreshedPrincipal(managerClient);
        await TestAccountUtils.Elevate(managerClient, managerEmail, cancellationToken);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.DeleteClaims(managerId, [Quota(AppQuotas.MaxPrivilegedSessions, "1")], cancellationToken), "She lifted her own limit back to the default.");

        // ---- Given in a team, a feature holds only there; a number only global admins set holds in all of them ----
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxTenants, "9")], cancellationToken), "Only global admins set it.");

        await users.UpdateClaims(memberId, [Quota(AppQuotas.MaxTenants, "1")], cancellationToken);
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.DeleteClaims(memberId, [Quota(AppQuotas.MaxTenants, "1")], cancellationToken), "Nor take it away.");

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var tenantIds = await dbContext.UserClaims.Where(uc => uc.UserId == memberId).ToDictionaryAsync(uc => $"{uc.ClaimType}={uc.ClaimValue}", uc => uc.TenantId, cancellationToken);

            Assert.AreEqual(TenantConfiguration.SeededTenantId, tenantIds[$"{AppClaimTypes.FEATURES}={AppFeatures.Management.Notifications_Send}"]);
            Assert.IsNull(tenantIds[$"{AppClaimTypes.MAX_TENANTS}=1"]);
            Assert.IsNull(tenantIds[$"{AppClaimTypes.MAX_PRIVILEGED_SESSIONS}=2"]);
        }

        // ---- Free licenses are given only by those who give them, and count wherever they were given ----
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => managersUsers.UpdateClaims(memberId, [Quota(AppQuotas.MaxFreeLicenses, "7")], cancellationToken));

        await users.UpdateClaims(memberId, [Quota(AppQuotas.MaxFreeLicenses, "7")], cancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.AreEqual(7, await scope.ServiceProvider.GetRequiredService<FreeLicenses>().Allowed(memberId, cancellationToken));
        }

        await RefreshedPrincipal(memberClient);
        await TestAccountUtils.Elevate(memberClient, memberEmail, cancellationToken);
        var membersTenants = memberClient.GetController<ITenantController>();

        var ownTenant = await membersTenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await memberClient.AuthManager.SwitchTenant(ownTenant.Id, cancellationToken));

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => membersTenants.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken),
            "The limit set while she was in another tenant didn't hold in her own.");
        Assert.AreEqual(2, (await RefreshedPrincipal(memberClient)).GetQuota(AppQuotas.MaxPrivilegedSessions), "Her own number of devices didn't follow her into her own tenant.");
    }

    /// <summary>
    /// The admin groups hold every quota at its highest by their name, with no number stored for them: a global admin's own
    /// quotas are the highest, her free licenses included. The admin of a team she has just created holds the app's default
    /// of each like anyone else, and gives nobody another number.
    /// </summary>
    [TestMethod]
    public async Task AdminGroupsHoldEveryQuotaAtItsHighest()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var maxVoiceCallMinutes = server.ApiApp.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerApiSettings>>().Value.MaxVoiceCallMinutes;

        await using var adminClient = server.CreateAppClient();
        var (_, adminId) = await TestAccountUtils.CreateAndSignIn(adminClient, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(adminClient, adminId, cancellationToken);

        var globalAdmin = await RefreshedPrincipal(adminClient);
        Assert.AreEqual(AppQuotas.UNLIMITED, globalAdmin.GetQuota(AppQuotas.MaxPrivilegedSessions));
        Assert.AreEqual(maxVoiceCallMinutes, globalAdmin.GetQuota(AppQuotas.MaxVoiceCallMinutes), "A quota that takes no -1 is held at its ceiling.");
        Assert.AreEqual(AppQuotas.UNLIMITED, globalAdmin.GetQuota(AppQuotas.MaxTenants));
        Assert.AreEqual(AppQuotas.UNLIMITED, globalAdmin.GetQuota(AppQuotas.MaxFreeLicenses));

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            Assert.AreEqual(AppClaimTypes.UNLIMITED_FREE_LICENSES, await scope.ServiceProvider.GetRequiredService<FreeLicenses>().Allowed(adminId, cancellationToken));
        }

        // ---- The admin of a team she has just created ----
        await using var tenantAdminClient = server.CreateAppClient();
        var (tenantAdminEmail, tenantAdminId) = await TestAccountUtils.CreateAndSignIn(tenantAdminClient, cancellationToken);
        await TestAccountUtils.Elevate(tenantAdminClient, tenantAdminEmail, cancellationToken);

        var ownTenant = await tenantAdminClient.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await tenantAdminClient.AuthManager.SwitchTenant(ownTenant.Id, cancellationToken));

        var tenantAdmin = await RefreshedPrincipal(tenantAdminClient);
        var defaultPrivilegedSessions = int.Parse((await tenantAdminClient.GetController<IRoleManagementController>().GetQuotaDefaults(cancellationToken)).Single(c => c.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS).ClaimValue!, CultureInfo.InvariantCulture);
        Assert.AreEqual(defaultPrivilegedSessions, tenantAdmin.GetQuota(AppQuotas.MaxPrivilegedSessions));
        Assert.IsNull(tenantAdmin.GetQuota(AppQuotas.MaxVoiceCallMinutes));
        Assert.IsNull(tenantAdmin.GetQuota(AppQuotas.MaxTenants));
        Assert.IsNull(tenantAdmin.GetQuota(AppQuotas.MaxFreeLicenses));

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
                await Assert.ThrowsExactlyAsync<ForbiddenException>(() => tenantAdminsUsers.AddClaims(userId, [Quota(quota, "1")], cancellationToken), $"A team admin set {quota.Name}.");
            }

            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => tenantAdminsRoles.AddClaims(groupId, [Quota(quota, "1")], cancellationToken), $"A team admin set {quota.Name} for a user group.");
        }

        Assert.DoesNotContain(c => AppQuotas.Find(c.ClaimType) is not null, (await tenantAdminsUsers.GetClaims(tenantAdminId, cancellationToken)).GroupClaims, "The Users page shows a quota her admin group doesn't hold.");
    }

    private static ClaimDto Feature(string feature) => new() { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature };

    private static ClaimDto Quota(AppQuota quota, string value) => new() { ClaimType = quota.ClaimType, ClaimValue = value };

    private static async Task<ClaimsPrincipal> RefreshedPrincipal(AppClient client)
    {
        var accessToken = await client.AuthManager.RefreshToken(requestedBy: nameof(UserFeaturesAndQuotasTests));

        return IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false);
    }

    private Task JoinTheSeededTenant(AppTestServer server, AppClient client, Guid userId) => JoinTenant(server, client, userId, TenantConfiguration.SeededTenantId);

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
}
