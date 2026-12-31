using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Server.Api.Features.Tenants;

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// Managing a tenant's users and user groups reaches the tenant's own members, and its admins only by another admin.
/// Seeing the users of every tenant is Users_Manage_Global's.
/// </summary>
[TestClass]
public class ManagingUsersStaysInTheTenantTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("disabled")]
    [DataRow("signed out")]
    [DataRow("signed out of one device")]
    [DataRow("removed")]
    public async Task ATenantsAdmin_Should_BeManagedOnlyByAnotherAdmin(string what)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, _) = await TenantTestUtils.CreateTenant(ownerClient, cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var adminId = await TenantTestUtils.Join(adminClient, ownerClient, tenantId, cancellationToken, AppRoles.TenantAdmin);

        await using var managerClient = server.CreateAppClient();
        await TenantTestUtils.Join(managerClient, ownerClient, tenantId, cancellationToken, feature: AppFeatures.Management.Users_Manage);

        var ownersUsers = ownerClient.GetController<IUserManagementController>();
        var adminsSessionId = (await ownersUsers.GetUserSessions(adminId, cancellationToken)).Single().Id;

        Task Act(IUserManagementController users) => what switch
        {
            "disabled" => users.Disable(adminId, cancellationToken),
            "signed out" => users.RevokeAllUserSessions(adminId, cancellationToken),
            "signed out of one device" => users.RevokeUserSession(adminsSessionId, cancellationToken),
            _ => users.Delete(adminId, cancellationToken)
        };

        var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(() => Act(managerClient.GetController<IUserManagementController>()), $"The admin was {what} by someone who only manages the users.");
        Assert.AreEqual(AppStrings.UserCantManageTenantAdminErrorMessage, refused.Message);
        Assert.HasCount(1, await ownersUsers.GetUserSessions(adminId, cancellationToken));

        await Act(ownersUsers);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        Assert.IsFalse(await scope.ServiceProvider.GetRequiredService<AppDbContext>().UserSessions.AnyAsync(session => session.UserId == adminId, cancellationToken));
    }

    [TestMethod]
    public async Task ARemovedMembersSessions_Should_EndInTheActivityLogToo()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var (tenantId, ownerId) = await TenantTestUtils.CreateTenant(ownerClient, cancellationToken);

        await using var memberClient = server.CreateAppClient();
        var memberId = await TenantTestUtils.Join(memberClient, ownerClient, tenantId, cancellationToken);

        await ownerClient.GetController<IUserManagementController>().Delete(memberId, cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.IsFalse(await dbContext.UserSessions.AnyAsync(session => session.UserId == memberId, cancellationToken));

        var ended = await dbContext.AuditEntries.SingleAsync(row => row.AboutUserId == memberId && row.Action == AuditAction.SessionRevoked, cancellationToken);
        Assert.AreEqual((ownerId, tenantId), (ended.UserId, ended.TenantId));
    }

    [TestMethod]
    public async Task AManagerOfTenantsAndGroups_Should_SeeNoOtherTenantsPeople()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var elsewhereClient = server.CreateAppClient();
        var (_, strangerId) = await TenantTestUtils.CreateTenant(elsewhereClient, cancellationToken);

        await using var managerClient = server.CreateAppClient();
        await UserGroupTestUtils.SignInWithFeatures(managerClient, cancellationToken, AppFeatures.Management.Roles_Manage, AppFeatures.Management.Tenant_Manage_Global);
        var roles = managerClient.GetController<IRoleManagementController>();

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken);
        var stranger = new ODataQuery { Filter = $"Id eq {strangerId}" }.ToString()!;

        Assert.IsEmpty((await roles.WithQuery(stranger).GetNonMembers(groupId, cancellationToken)).Items, "Someone of another tenant could be added.");
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => roles.SetUserRole(new() { RoleId = groupId, UserId = strangerId, IsInRole = true }, cancellationToken));

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserRoles.AddAsync(new() { RoleId = groupId, UserId = strangerId, TenantId = TenantConfiguration.FallbackTenantId }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        Assert.IsEmpty((await roles.WithQuery(stranger).GetMembers(groupId, cancellationToken)).Items, "Someone of another tenant is shown.");
    }

    /// <summary>What a global admin gives is the current tenant's too, so it would do nothing for someone who isn't in it.</summary>
    [TestMethod]
    public async Task ATenantsRights_Should_BeForItsMembers()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var elsewhereClient = server.CreateAppClient();
        var (_, strangerId) = await TenantTestUtils.CreateTenant(elsewhereClient, cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var users = adminClient.GetController<IUserManagementController>();
        var roles = adminClient.GetController<IRoleManagementController>();

        List<ClaimDto> feature = [UserGroupTestUtils.Feature(AppFeatures.Management.Users_View)];
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => users.AddClaims(strangerId, feature, cancellationToken), "A feature was given in a tenant they aren't in.");
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => users.UpdateClaims(strangerId, feature, cancellationToken));

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken);
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => roles.SetUserRole(new() { RoleId = groupId, UserId = strangerId, IsInRole = true }, cancellationToken), "They joined a group of a tenant they aren't in.");
        Assert.IsEmpty((await roles.WithQuery($"$filter=Id eq {strangerId}").GetNonMembers(groupId, cancellationToken)).Items, "They are offered to a group that refuses them.");

        // What holds in every tenant is theirs wherever they are.
        await users.UpdateClaims(strangerId, [UserGroupTestUtils.Quota(AppQuotas.MaxTenants, "7")], cancellationToken);
        Assert.HasCount(1, (await users.GetClaims(strangerId, cancellationToken)).Claims);
    }
}
