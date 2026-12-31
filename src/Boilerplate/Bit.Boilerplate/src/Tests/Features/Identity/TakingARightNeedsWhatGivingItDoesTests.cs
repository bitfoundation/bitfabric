//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Whoever manages user groups takes people out of a group, empties it or deletes it only when they could give what the
/// group gives. What a group stores of a feature the app no longer has, or above a ceiling lowered since, stops nobody.
/// The app keeps one enabled global admin.
/// </summary>
[TestClass]
public class TakingARightNeedsWhatGivingItDoesTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow("one member")]
    [DataRow("every member")]
    [DataRow("the group")]
    public async Task AManager_Should_TakeAwayOnlyWhatTheyCouldGive(string what)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var adminsRoles = adminClient.GetController<IRoleManagementController>();

        var richerGroupId = await UserGroupTestUtils.CreateGroup(adminsRoles, cancellationToken, UserGroupTestUtils.Feature(AppFeatures.Management.Users_Manage));
        var leanerGroupId = await UserGroupTestUtils.CreateGroup(adminsRoles, cancellationToken, UserGroupTestUtils.Feature(AppFeatures.Management.Roles_Manage));

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);
        await adminsRoles.SetUserRole(new() { RoleId = richerGroupId, UserId = memberId, IsInRole = true }, cancellationToken);
        await adminsRoles.SetUserRole(new() { RoleId = leanerGroupId, UserId = memberId, IsInRole = true }, cancellationToken);

        await using var managerClient = server.CreateAppClient();
        await UserGroupTestUtils.SignInWithFeatures(managerClient, cancellationToken, AppFeatures.Management.Roles_Manage);
        var managersRoles = managerClient.GetController<IRoleManagementController>();

        Task TakeAway(Guid groupId) => what switch
        {
            "one member" => managersRoles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = false }, cancellationToken),
            "every member" => managersRoles.RemoveAllUsersFromRole(groupId, cancellationToken),
            _ => managersRoles.Delete(groupId, cancellationToken)
        };

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => TakeAway(richerGroupId), $"A manager took away {what}, which they couldn't give back.");
        Assert.IsTrue(await UserGroupTestUtils.IsInGroup(server, memberId, richerGroupId, cancellationToken));

        await TakeAway(leanerGroupId);
        Assert.IsFalse(await UserGroupTestUtils.IsInGroup(server, memberId, leanerGroupId, cancellationToken));
    }

    [TestMethod]
    public async Task AGroupWithAFeatureTheAppNoLongerHas_Should_TakeMembers()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken, UserGroupTestUtils.Feature(AppFeatures.Management.Audit_View));
        await StoreClaim(server, groupId, UserGroupTestUtils.Feature("99.9"));

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);

        await roles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = true }, cancellationToken);
        Assert.IsTrue(await UserGroupTestUtils.IsInGroup(server, memberId, groupId, cancellationToken));
    }

    //#if (signalR == true)
    [TestMethod]
    public async Task AGroupAboveACeilingLoweredSince_Should_TakeMembers()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration => configuration["MaxVoiceCallMinutes"] = "5").Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken);
        await StoreClaim(server, groupId, UserGroupTestUtils.Quota(AppQuotas.MaxVoiceCallMinutes, "10"));

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);

        await roles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = true }, cancellationToken);
        Assert.IsTrue(await UserGroupTestUtils.IsInGroup(server, memberId, groupId, cancellationToken));

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => roles.UpdateClaims(groupId, [UserGroupTestUtils.Quota(AppQuotas.MaxVoiceCallMinutes, "6")], cancellationToken),
            "A number being set is still held to the ceiling.");
    }
    //#endif

    /// <summary><c>DoNotParallelize</c>: for its duration, the only global admin of the shared database is this test's own.</summary>
    [TestMethod, DoNotParallelize]
    public async Task TheLastGlobalAdmin_Should_Stay()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminId, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();

        await using var secondClient = server.CreateAppClient();
        var (_, secondId) = await UserGroupTestUtils.SignInWithFeatures(secondClient, cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var globalAdminRoleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync(cancellationToken);
        var otherAdminIds = await dbContext.UserRoles.Where(ur => ur.RoleId == globalAdminRoleId && ur.UserId != adminId).Select(ur => ur.UserId).ToArrayAsync(cancellationToken);
        await dbContext.UserRoles.Where(ur => ur.RoleId == globalAdminRoleId && ur.UserId != adminId).ExecuteDeleteAsync(cancellationToken);

        try
        {
            await AssertRefused("taken out", () => roles.SetUserRole(new() { RoleId = globalAdminRoleId, UserId = adminId, IsInRole = false }, cancellationToken));

            // One who is disabled can't take over.
            await roles.SetUserRole(new() { RoleId = globalAdminRoleId, UserId = secondId, IsInRole = true }, cancellationToken);
            await dbContext.Users.Where(user => user.Id == secondId).ExecuteUpdateAsync(user => user.SetProperty(u => u.DisabledOn, DateTimeOffset.UtcNow), cancellationToken);
            await AssertRefused("taken out", () => roles.SetUserRole(new() { RoleId = globalAdminRoleId, UserId = adminId, IsInRole = false }, cancellationToken));

            await AssertRefused("erased", () => adminClient.GetController<IUserController>().Delete(cancellationToken));

            await dbContext.Users.Where(user => user.Id == secondId).ExecuteUpdateAsync(user => user.SetProperty(u => u.DisabledOn, (DateTimeOffset?)null), cancellationToken);
            await adminClient.GetController<IUserController>().Delete(cancellationToken);
            Assert.IsFalse(await dbContext.Users.AnyAsync(user => user.Id == adminId, cancellationToken));
        }
        finally
        {
            await dbContext.UserRoles.Where(ur => ur.UserId == secondId).ExecuteDeleteAsync(CancellationToken.None);
            await dbContext.UserRoles.AddRangeAsync(otherAdminIds.Select(userId => new UserRole { UserId = userId, RoleId = globalAdminRoleId }), CancellationToken.None);
            await dbContext.SaveChangesAsync(CancellationToken.None);
        }

        static async Task AssertRefused(string what, Func<Task> take)
        {
            var refused = await Assert.ThrowsExactlyAsync<BadRequestException>(take, $"The last global admin was {what}.");
            Assert.AreEqual(AppStrings.UserCantUnassignAllGlobalAdminsErrorMessage, refused.Message);
        }
    }

    private async Task StoreClaim(AppTestServer server, Guid groupId, ClaimDto claim)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await dbContext.RoleClaims.AddAsync(new() { RoleId = groupId, ClaimType = claim.ClaimType, ClaimValue = claim.ClaimValue }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);
    }
}
