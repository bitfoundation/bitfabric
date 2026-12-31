using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Identity;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Tests.Features.Identity;

namespace Bit.Fabric.Tests.Features.Licensing;

/// <summary>
/// How many projects an account gets a free license for (bitfabric-internal/specs/product.md, Some accounts get more free
/// licenses): one, unless a global admin gives one of its User groups another number, or no limit, on the group's Quota tab.
/// </summary>
public partial class LicenseTests
{
    /// <summary>
    /// A project counts for the account that got its first free license: the same project in a new repository, or renewed by a
    /// teammate, takes nothing, while another project is refused.
    /// </summary>
    [TestMethod]
    public async Task AnAccount_Should_GetOneProjectsFreeLicense_AndRenewIt_ButNotASecondProjects()
    {
        await using var server = await StartServer();
        await using var owner = await SignIn(server, await TestUsers.SignUp(server, TestContext.CancellationToken));
        var licenses = owner.GetController<ILicenseController>();
        var team = await CreateTeam(owner, "Contoso Labs");
        var (first, second) = (Guid.NewGuid(), Guid.NewGuid());

        await licenses.Issue(new() { Project = first, Name = "Contoso", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
        await licenses.Issue(new() { Project = first, Name = "Contoso", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);

        var refused = await Assert.ThrowsExactlyAsync<ConflictException>(() => licenses.Issue(new() { Project = second, Name = "Fabrikam", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken));
        Assert.AreEqual(nameof(AppStrings.LicenseFreeLicenseUsed), refused.Key);

        var teammateEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await Join(server, team, teammateEmail);
        await using var teammate = await SignIn(server, teammateEmail);
        var teammates = teammate.GetController<ILicenseController>();

        await teammates.Issue(new() { Project = first, Name = "Contoso", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
        await teammates.Issue(new() { Project = second, Name = "Fabrikam", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
    }

    /// <summary>The same project in another of the account's teams is no second project, and still leaves none for another one.</summary>
    [TestMethod]
    public async Task TheAccountsProject_Should_GetItsLicenseInAnotherTeamToo_AndStillCountOnce()
    {
        await using var server = await StartServer();
        await using var client = await SignIn(server, await TestUsers.SignUp(server, TestContext.CancellationToken));
        var licenses = client.GetController<ILicenseController>();
        var project = Guid.NewGuid();
        var commit = NewCommit();

        await licenses.Issue(new() { Project = project, Name = "Contoso", Commit = commit, TeamId = await CreateTeam(client, "Contoso") }, TestContext.CancellationToken);
        var team = await CreateTeam(client, "Contoso Labs");
        var moved = await licenses.Issue(new() { Project = project, Name = "Contoso", Commit = commit, TeamId = team }, TestContext.CancellationToken);

        Assert.AreEqual("Contoso Labs", moved.Holder);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => licenses.Issue(new() { Project = Guid.NewGuid(), Name = "Fabrikam", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken));
    }

    /// <summary>
    /// A global admin gives a User group of their own team three free licenses and adds a customer, who is in another team,
    /// to it: the projects the customer licenses next take them up to the third. Unlimited, the fourth gets one too; taken
    /// back to the default, the licenses the customer got stay and renew, and another project is refused.
    /// </summary>
    [TestMethod]
    public async Task AGlobalAdmin_Should_GiveAUserGroupsMembersMoreFreeLicenses_OrNoLimit()
    {
        await using var server = await StartServer(configuration => configuration["Licensing:FreeLicenses"] = "1");
        await using var admin = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(admin, TestContext.CancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(admin, adminId, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(admin, adminEmail, TestContext.CancellationToken);
        var roles = admin.GetController<IRoleManagementController>();

        var customerEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await using var customer = await SignIn(server, customerEmail);
        var licenses = customer.GetController<ILicenseController>();
        var team = await CreateTeam(customer, "Northwind");
        var projects = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };

        await licenses.Issue(new() { Project = projects[0], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);

        var group = await roles.Create(new() { Id = Guid.CreateVersion7(), Name = $"partners-{Guid.NewGuid():N}" }, TestContext.CancellationToken);
        await roles.AddClaims(group.Id, [FreeLicensesClaim("3")], TestContext.CancellationToken);
        await roles.SetUserRole(new() { RoleId = group.Id, UserId = await UserIdOf(server, customerEmail), IsInRole = true }, TestContext.CancellationToken);

        await licenses.Issue(new() { Project = projects[1], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
        await licenses.Issue(new() { Project = projects[2], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);

        var refused = await Assert.ThrowsExactlyAsync<ConflictException>(() => licenses.Issue(new() { Project = projects[3], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken));
        Assert.AreEqual(nameof(AppStrings.LicenseFreeLicensesUsed), refused.Key);
        Assert.Contains("3", refused.Message);

        await roles.UpdateClaims(group.Id, [FreeLicensesClaim("-1")], TestContext.CancellationToken);
        await licenses.Issue(new() { Project = projects[3], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);

        await roles.DeleteClaims(group.Id, [FreeLicensesClaim("-1")], TestContext.CancellationToken);
        await licenses.Issue(new() { Project = projects[3], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => licenses.Issue(new() { Project = projects[4], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken));

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => roles.AddClaims(group.Id, [FreeLicensesClaim("-2")], TestContext.CancellationToken));
    }

    /// <summary>
    /// Only a global admin gives free licenses: a team's admin can neither set the number on a group of their team nor add
    /// anyone to a group a global admin set it on, since the number holds in every team.
    /// </summary>
    [TestMethod]
    public async Task FreeLicenses_Should_BeOnlyAGlobalAdminsToGive()
    {
        await using var server = await StartServer();
        var ownerEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await using var owner = await SignIn(server, ownerEmail);
        var team = await CreateTeam(owner, "Contoso Labs");
        Assert.IsTrue(await owner.AuthManager.SwitchTenant(team, TestContext.CancellationToken));
        await TestAccountUtils.Elevate(owner, ownerEmail, TestContext.CancellationToken);
        var ownersRoles = owner.GetController<IRoleManagementController>();

        var ownGroup = await ownersRoles.Create(new() { Id = Guid.CreateVersion7(), Name = $"friends-{Guid.NewGuid():N}" }, TestContext.CancellationToken);
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => ownersRoles.AddClaims(ownGroup.Id, [FreeLicensesClaim("10")], TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => ownersRoles.UpdateClaims(ownGroup.Id, [FreeLicensesClaim("10")], TestContext.CancellationToken));

        await using var admin = server.CreateAppClient();
        var (adminEmail, adminId) = await TestAccountUtils.CreateAndSignIn(admin, TestContext.CancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(admin, adminId, TestContext.CancellationToken);
        Assert.IsTrue(await admin.AuthManager.SwitchTenant(team, TestContext.CancellationToken));
        await TestAccountUtils.Elevate(admin, adminEmail, TestContext.CancellationToken);
        var adminsRoles = admin.GetController<IRoleManagementController>();

        var partners = await adminsRoles.Create(new() { Id = Guid.CreateVersion7(), Name = $"partners-{Guid.NewGuid():N}" }, TestContext.CancellationToken);
        await adminsRoles.AddClaims(partners.Id, [FreeLicensesClaim("10")], TestContext.CancellationToken);

        var ownerId = await UserIdOf(server, ownerEmail);
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => ownersRoles.SetUserRole(new() { RoleId = partners.Id, UserId = ownerId, IsInRole = true }, TestContext.CancellationToken));

        Assert.Contains(AppFeatures.System.FreeLicenses_Manage, AppFeatures.GetGlobalAdminFeatures().Select(feature => feature.Value).ToArray());
        Assert.DoesNotContain(AppFeatures.System.FreeLicenses_Manage, AppFeatures.GetTenantAdminFeatures().Select(feature => feature.Value).ToArray());
        Assert.DoesNotContain(AppFeatures.System.FreeLicenses_Manage, AppFeatures.GetMembersFeatures().Select(feature => feature.Value).ToArray());
    }

    private static ClaimDto FreeLicensesClaim(string value) => new() { ClaimType = AppClaimTypes.MAX_FREE_LICENSES, ClaimValue = value };

    /// <summary>Makes the account a member of the team, as an accepted invitation does.</summary>
    private async Task Join(AppTestServer server, Guid team, string email)
    {
        var userId = await UserIdOf(server, email);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await dbContext.TenantMemberships.AddAsync(new TenantMembership { Id = Guid.NewGuid(), TenantId = team, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);
    }
}
