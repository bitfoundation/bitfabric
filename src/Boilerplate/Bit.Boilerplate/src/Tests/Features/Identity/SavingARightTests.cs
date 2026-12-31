using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Saving on the User groups and Users pages leaves what the admin asked for, whatever another admin saved since the page
/// was opened: a member is in or out, a feature is given, a quota is cleared. A save that fails leaves nothing.
/// </summary>
[TestClass]
public class SavingARightTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AMemberAddedOrRemovedTwice_Should_BeWhereTheAdminPutThem()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken);

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);

        for (var i = 0; i < 2; i++)
        {
            await roles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = true }, cancellationToken);
        }
        Assert.IsTrue(await UserGroupTestUtils.IsInGroup(server, memberId, groupId, cancellationToken), "Added twice, they are out.");

        for (var i = 0; i < 2; i++)
        {
            await roles.SetUserRole(new() { RoleId = groupId, UserId = memberId, IsInRole = false }, cancellationToken);
        }
        Assert.IsFalse(await UserGroupTestUtils.IsInGroup(server, memberId, groupId, cancellationToken), "Removed twice, they are in.");
    }

    [TestMethod]
    public async Task AFeatureGivenTwice_Should_BeGivenOnce()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();
        var users = adminClient.GetController<IUserManagementController>();

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);

        var users_View = UserGroupTestUtils.Feature(AppFeatures.Management.Users_View);
        var users_Manage = UserGroupTestUtils.Feature(AppFeatures.Management.Users_Manage);

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken, users_View);
        await roles.AddClaims(groupId, [users_View, users_Manage], cancellationToken);
        Assert.AreSequenceEqual(new[] { users_View.ClaimValue, users_Manage.ClaimValue }, await UserGroupTestUtils.ReadClaims(server, groupId, cancellationToken), SequenceOrder.InAnyOrder);

        await users.AddClaims(memberId, [users_View], cancellationToken);
        await users.AddClaims(memberId, [users_View, users_Manage], cancellationToken);
        Assert.AreSequenceEqual(new[] { users_View.ClaimValue, users_Manage.ClaimValue }, (await users.GetClaims(memberId, cancellationToken)).Claims.Select(c => c.ClaimValue), SequenceOrder.InAnyOrder);
    }

    [TestMethod]
    [DataRow(true, DisplayName = "giving")]
    [DataRow(false, DisplayName = "taking away")]
    public async Task ASaveThatFailsHalfway_Should_LeaveTheGroupAsItWas(bool give)
    {
        var cancellationToken = TestContext.CancellationToken;
        var failing = new FailingSave();

        await using var server = new AppTestServer();
        await server.Build(configureTestServices: services => services.ConfigureDbContext<AppDbContext>(options => options.AddInterceptors(failing))).Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();

        var features = new[] { AppFeatures.Management.Users_View, AppFeatures.Management.Users_Manage, AppFeatures.Management.Roles_Manage }.Select(UserGroupTestUtils.Feature).ToArray();
        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken, give ? [] : features);

        // The first save goes through, and the database is gone by the next one.
        failing.After = 1;
        try
        {
            await (give ? roles.AddClaims(groupId, [.. features], cancellationToken) : roles.DeleteClaims(groupId, [.. features], cancellationToken));
        }
        catch (UnknownException) { }
        failing.After = null;

        var stored = (await UserGroupTestUtils.ReadClaims(server, groupId, cancellationToken)).Length;
        Assert.IsTrue(stored is 0 or 3, $"{stored} of 3 features are stored.");
    }

    /// <summary>The number the page shows is the one it was opened with, so it can differ from the one stored now.</summary>
    [TestMethod]
    public async Task ClearingAQuota_Should_ClearTheNumberStoredNow()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var adminClient = server.CreateAppClient();
        var (_, grant) = await UserGroupTestUtils.SignInGlobalAdmin(adminClient, cancellationToken);
        await using var _ = grant;
        var roles = adminClient.GetController<IRoleManagementController>();
        var users = adminClient.GetController<IUserManagementController>();

        var groupId = await UserGroupTestUtils.CreateGroup(roles, cancellationToken, UserGroupTestUtils.Quota(AppQuotas.MaxPrivilegedSessions, "30"));
        await roles.DeleteClaims(groupId, [UserGroupTestUtils.Quota(AppQuotas.MaxPrivilegedSessions, "10")], cancellationToken);
        Assert.IsEmpty(await UserGroupTestUtils.ReadClaims(server, groupId, cancellationToken), "The group keeps its number.");

        await using var memberClient = server.CreateAppClient();
        var (_, memberId) = await UserGroupTestUtils.SignInWithFeatures(memberClient, cancellationToken);
        await users.AddClaims(memberId, [UserGroupTestUtils.Quota(AppQuotas.MaxPrivilegedSessions, "30")], cancellationToken);
        await users.DeleteClaims(memberId, [UserGroupTestUtils.Quota(AppQuotas.MaxPrivilegedSessions, "10")], cancellationToken);
        Assert.IsEmpty((await users.GetClaims(memberId, cancellationToken)).Claims, "The user keeps their number.");
    }

    /// <summary>Lets this many saves of a group's rights through, then fails the next ones.</summary>
    private sealed class FailingSave : SaveChangesInterceptor
    {
        public int? After { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (After is not null && eventData.Context!.ChangeTracker.Entries<RoleClaim>().Any(entry => entry.State is EntityState.Added or EntityState.Deleted) && After-- is 0)
                throw new IOException("The database is gone.");

            return new(result);
        }
    }
}
