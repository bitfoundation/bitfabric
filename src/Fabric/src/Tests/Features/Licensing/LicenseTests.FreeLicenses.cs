using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Licensing;

namespace Bit.Fabric.Tests.Features.Licensing;

/// <summary>
/// How many projects an account gets a free license for (bitfabric-internal/specs/product.md, Some accounts get more free
/// licenses): one, unless a global admin gives it another number on the Users page.
/// </summary>
public partial class LicenseTests
{
    /// <summary>
    /// A project counts for the account that got its first free license: the same project in a new repository, or renewed by a
    /// teammate, takes nothing, while another project is refused, saying a license for it comes with the Pro plan.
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
        Assert.Contains("Pro plan", refused.Message);

        var teammateEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await Join(server, team, teammateEmail);
        await using var teammate = await SignIn(server, teammateEmail);
        var teammates = teammate.GetController<ILicenseController>();

        await teammates.Issue(new() { Project = first, Name = "Contoso", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
        await teammates.Issue(new() { Project = second, Name = "Fabrikam", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
    }

    /// <summary>
    /// A global admin gives an account three free licenses, which take the projects it licenses next up to the third, and
    /// takes the number back to the default, which leaves the licenses it got in place and renewable.
    /// </summary>
    [TestMethod]
    public async Task AGlobalAdmin_Should_GiveAnAccountMoreFreeLicenses_AndTakeThemBack()
    {
        await using var server = await StartServer(configuration => configuration["Licensing:FreeLicenses"] = "1");
        await using var admin = await SignInAsGlobalAdmin(server);
        var customerEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var customerId = await UserIdOf(server, customerEmail);
        await using var customer = await SignIn(server, customerEmail);
        var licenses = customer.GetController<ILicenseController>();
        var team = await CreateTeam(customer, "Northwind");
        var projects = new[] { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        var freeLicenses = admin.GetController<IFreeLicenseController>();

        await licenses.Issue(new() { Project = projects[0], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);

        var before = await freeLicenses.Get(customerId, TestContext.CancellationToken);
        Assert.IsNull(before.Licenses, "No number of its own: the default.");
        Assert.AreEqual(1, before.Default);
        Assert.AreEqual(1, before.Used);

        var given = await freeLicenses.Set(new() { UserId = customerId, Licenses = 3, Version = before.Version }, TestContext.CancellationToken);
        Assert.AreEqual(3, given.Licenses);
        Assert.AreEqual(1, given.Used);

        await licenses.Issue(new() { Project = projects[1], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
        await licenses.Issue(new() { Project = projects[2], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);

        var refused = await Assert.ThrowsExactlyAsync<ConflictException>(() => licenses.Issue(new() { Project = projects[3], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken));
        Assert.AreEqual(nameof(AppStrings.LicenseFreeLicensesUsed), refused.Key);
        Assert.Contains("3", refused.Message);

        var used = await freeLicenses.Get(customerId, TestContext.CancellationToken);
        Assert.AreEqual(3, used.Used);

        var again = await freeLicenses.Set(new() { UserId = customerId, Licenses = 3, Version = used.Version }, TestContext.CancellationToken);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => freeLicenses.Set(new() { UserId = customerId, Licenses = 5, Version = used.Version }, TestContext.CancellationToken), "A number read before someone else changed it.");

        var back = await freeLicenses.Set(new() { UserId = customerId, Licenses = null, Version = again.Version }, TestContext.CancellationToken);
        Assert.IsNull(back.Licenses);
        Assert.AreEqual(3, back.Used, "The licenses it got stay.");

        await licenses.Issue(new() { Project = projects[2], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken);
        await Assert.ThrowsExactlyAsync<ConflictException>(() => licenses.Issue(new() { Project = projects[3], Name = "Northwind", Commit = NewCommit(), TeamId = team }, TestContext.CancellationToken));
    }

    /// <summary>Only a global admin sees or changes an account's free licenses: the account itself and a team's admin don't.</summary>
    [TestMethod]
    public async Task FreeLicenses_Should_BeOnlyAGlobalAdminsToChange()
    {
        await using var server = await StartServer();
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var userId = await UserIdOf(server, email);
        await using var client = await SignIn(server, email);
        await CreateTeam(client, "Contoso Labs");
        var freeLicenses = client.GetController<IFreeLicenseController>();

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => freeLicenses.Get(userId, TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => freeLicenses.Set(new() { UserId = userId, Licenses = 10 }, TestContext.CancellationToken));

        Assert.Contains(AppFeatures.System.FreeLicenses_Manage, AppFeatures.GetGlobalAdminFeatures().Select(feature => feature.Value).ToArray());
        Assert.DoesNotContain(AppFeatures.System.FreeLicenses_Manage, AppFeatures.GetTenantAdminFeatures().Select(feature => feature.Value).ToArray());
        Assert.DoesNotContain(AppFeatures.System.FreeLicenses_Manage, AppFeatures.GetDemoFeatures().Select(feature => feature.Value).ToArray());
    }

    /// <summary>An account of its own in the seeded g-admin role, signed in after it joined, so its token carries the role.</summary>
    private async Task<AppClient> SignInAsGlobalAdmin(AppTestServer server)
    {
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userId = await dbContext.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync(TestContext.CancellationToken);
            var roleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync(TestContext.CancellationToken);

            await dbContext.UserRoles.AddAsync(new UserRole { UserId = userId, RoleId = roleId }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        return await SignIn(server, email);
    }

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
