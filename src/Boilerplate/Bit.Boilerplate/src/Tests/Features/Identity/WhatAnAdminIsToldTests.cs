//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>What the User groups page's api answers: what a refusal says is missing, how long a text may be, and what the lists of a group's members tell.</summary>
[TestClass]
public class WhatAnAdminIsToldTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ARefusedGrant_Should_NameWhatIsMissing()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var managerClient = server.CreateAppClient();
        await UserGroupTestUtils.SignInWithFeatures(managerClient, cancellationToken, AppFeatures.Management.Roles_Manage);
        var roles = managerClient.GetController<IRoleManagementController>();
        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken);

        var refused = await Assert.ThrowsExactlyAsync<ForbiddenException>(() => roles.AddClaims(groupId, [UserGroupTestUtils.Feature(AppFeatures.Management.Users_Manage)], cancellationToken));
        Assert.Contains(AppStrings.FeatureUsersManage, refused.Message);

        //#if (multitenant == true)
        // Only a tenant manager sets a quota there, so the feature is what is missing.
        refused = await Assert.ThrowsExactlyAsync<ForbiddenException>(() => roles.AddClaims(groupId, [UserGroupTestUtils.Quota(AppQuotas.MaxPrivilegedSessions, "99")], cancellationToken));
        Assert.Contains(AppStrings.FeatureTenantManageGlobal, refused.Message);
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        var ownLimit = (await roles.GetQuotaDefaults(cancellationToken)).Single(quota => quota.ClaimType == AppClaimTypes.MAX_PRIVILEGED_SESSIONS).ClaimValue!;
        refused = await Assert.ThrowsExactlyAsync<ForbiddenException>(() => roles.AddClaims(groupId, [UserGroupTestUtils.Quota(AppQuotas.MaxPrivilegedSessions, "99")], cancellationToken));
        Assert.Contains(ownLimit, refused.Message);
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
    }

    [TestMethod]
    public async Task AUserGroupsName_Should_FitItsColumn()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var managerClient = server.CreateAppClient();
        await UserGroupTestUtils.SignInWithFeatures(managerClient, cancellationToken, AppFeatures.Management.Roles_Manage);
        var roles = managerClient.GetController<IRoleManagementController>();

        var name = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        await roles.Create(new() { Name = name[..50] }, cancellationToken);
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => roles.Create(new() { Name = name[..51] }, cancellationToken));
    }

    //#if (notification == true || signalR == true)
    [TestMethod]
    public async Task AMessageToAUserGroup_Should_FitAPushNotification()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var managerClient = server.CreateAppClient();
        await UserGroupTestUtils.SignInWithFeatures(managerClient, cancellationToken, AppFeatures.Management.Roles_Manage);
        var roles = managerClient.GetController<IRoleManagementController>();
        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken);

        await roles.SendNotification(new() { RoleId = groupId, Message = new('a', SendNotificationToRoleDto.MaxMessageLength) }, cancellationToken);
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => roles.SendNotification(new() { RoleId = groupId, Message = new('a', SendNotificationToRoleDto.MaxMessageLength + 1) }, cancellationToken));
    }
    //#endif

    [TestMethod]
    public async Task AUserGroupsLists_Should_LeaveOutGenderAndBirthDate()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var memberClient = server.CreateAppClient();
        var (email, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);
        await memberClient.GetController<IUserController>().Update(new() { FullName = "Member", Gender = Gender.Other, BirthDate = new DateTimeOffset(1990, 1, 1, 0, 0, 0, TimeSpan.Zero) }, cancellationToken);

        await using var managerClient = server.CreateAppClient();
        await UserGroupTestUtils.SignInWithFeatures(managerClient, cancellationToken, AppFeatures.Management.Roles_Manage);
        var roles = managerClient.GetController<IRoleManagementController>();
        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken);
        var theMember = new ODataQuery { Filter = $"Id eq {memberId}" }.ToString()!;

        AssertNothingPersonal((await roles.WithQuery(theMember).GetNonMembers(groupId, cancellationToken)).Items.Single());
        await roles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = true }, cancellationToken);
        AssertNothingPersonal((await roles.WithQuery(theMember).GetMembers(groupId, cancellationToken)).Items.Single());

        void AssertNothingPersonal(UserDto listed)
        {
            Assert.AreEqual(email, listed.Email);
            Assert.IsNull(listed.Gender);
            Assert.IsNull(listed.BirthDate);
        }
    }
}
