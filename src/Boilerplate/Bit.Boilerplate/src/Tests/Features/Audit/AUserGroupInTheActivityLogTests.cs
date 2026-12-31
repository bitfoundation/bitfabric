using Boilerplate.Shared.Features.Audit;

namespace Boilerplate.Tests.Features.Audit;

/// <summary>What the activity log keeps of a user group once the group is gone.</summary>
[TestClass]
public class AUserGroupInTheActivityLogTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task ADeletedUserGroup_Should_LeaveWhatItGaveAndToWhomInTheLog()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (adminId, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken, UserGroupTestUtils.Feature(AppFeatures.Management.Users_View), UserGroupTestUtils.Quota(AppQuotas.MaxPrivilegedSessions, "7"));

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);
        await roles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = true }, cancellationToken);

        await roles.Delete(groupId, cancellationToken);

        var history = (await adminClient.GetController<IAuditController>().GetItemHistory(AuditItemType.UserGroup, groupId.ToString(), cancellationToken)).Items!;

        Assert.AreEqual(adminId, history.Single(row => row.Action is AuditAction.Deleted).UserId);
        Assert.AreEqual(memberId, history.Single(row => row.Action is AuditAction.MemberRemoved).AboutUserId);
        Assert.AreEqual(nameof(AppFeatures.Management.Users_View), history.Single(row => row.Action is AuditAction.FeatureRevoked).Changes.Single().Before);
        Assert.Contains(row => row.Action is AuditAction.QuotaChanged && row.Changes.Single() is { Before: "7", After: null }, history);
    }
}
