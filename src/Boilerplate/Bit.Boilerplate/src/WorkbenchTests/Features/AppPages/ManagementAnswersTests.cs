//+:cnd:noEmit
using BunitContext = Bunit.BunitContext;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Shared.Infrastructure.Exceptions;
using Boilerplate.Workbench.Infrastructure.Services.StandIns;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The people and the user groups the Users and User groups pages manage in a view, and what their stand-ins refuse as the server does.</summary>
[TestClass, TestCategory("UnitTest")]
public class ManagementAnswersTests
{
    public TestContext TestContext { get; set; } = default!;

    private static readonly WorkbenchScenario plain = new();

    private static BunitContext View(WorkbenchScenario scenario)
    {
        var view = WorkbenchBunit.Create();
        view.Services.GetRequiredService<WorkbenchScenarioState>().Set(scenario);
        return view;
    }

    private static IUserManagementController Users(BunitContext view) => view.Services.GetRequiredService<IUserManagementController>();

    private static IRoleManagementController Roles(BunitContext view) => view.Services.GetRequiredService<IRoleManagementController>();

    private async Task<RoleDto> Group(BunitContext view, string name) => (await Roles(view).GetRoles(TestContext.CancellationToken)).Items.Single(role => role.Name == name);

    [TestMethod]
    public async Task ThePeople_Should_HoldAFilledProfileALongNameAndSomeoneWithOnlyAPhoneNumber()
    {
        await using var view = View(plain);

        var people = (await Users(view).GetUsers(TestContext.CancellationToken)).Items;

        Assert.Contains(user => user.Gender is not null && user.BirthDate is not null, people);
        Assert.Contains(user => user.FullName is null && user.Email is null && user.PhoneNumber is not null, people);
        Assert.IsGreaterThan(40, people.Single(user => user.DisabledOn is not null).FullName!.Length);
    }

    [TestMethod]
    public async Task ALongList_Should_HoldAThousandPeople()
    {
        await using var view = View(plain.WithSwitch(WorkbenchSampleRows.AmountSwitch, WorkbenchSampleRows.Many));

        Assert.IsGreaterThan(900, (await Users(view).GetUsers(TestContext.CancellationToken)).TotalCount);
        Assert.IsGreaterThan(900, (await Roles(view).GetMembers((await Group(view, AppRoles.Members)).Id, TestContext.CancellationToken)).TotalCount);
    }

    [TestMethod]
    public async Task TheMembersGroup_Should_GiveWhatANewAppsGives()
    {
        await using var view = View(plain);

        var features = (await Roles(view).GetClaims((await Group(view, AppRoles.Members)).Id, TestContext.CancellationToken)).Select(claim => claim.ClaimValue);

        Assert.AreSequenceEqual(AppFeatures.GetMembersFeatures().Select(feature => feature.Value).Order(), features.Order());
    }

    [TestMethod]
    public async Task ThePersonsSessions_Should_HaveAVersionAConnectionAndOneWithoutAPlace()
    {
        await using var view = View(plain);

        var sessions = await Users(view).GetUserSessions(WorkbenchClaims.UserIdOf(1), TestContext.CancellationToken);

        Assert.IsTrue(sessions.Where(session => session.OAuthClientName is null).All(session => session.AppVersionCode is not null));
        Assert.Contains(session => session.Address is null, sessions);
        //#if (signalR == true)
        Assert.Contains(session => session.SignalRConnectionId is not null, sessions);
        //#endif
    }

    [TestMethod]
    public async Task ANameThatIsTakenOrBuiltIn_Should_BeRefused()
    {
        await using var view = View(plain);
        var support = await Group(view, WorkbenchDemoUsers.SupportRole);

        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => Roles(view).Create(new() { Name = "Support" }, TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => Roles(view).Create(new() { Name = AppRoles.Members }, TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => Roles(view).Update(new() { Id = support.Id, Name = AppRoles.GlobalAdmin }, TestContext.CancellationToken));

        // Its own name in capitals is still its own.
        Assert.AreEqual("SUPPORT", (await Roles(view).Update(new() { Id = support.Id, Name = "SUPPORT" }, TestContext.CancellationToken)).Name);
    }

    [TestMethod]
    public async Task TheLastGlobalAdmin_Should_StayInTheirGroup()
    {
        await using var view = View(plain);
        var admins = await Group(view, AppRoles.GlobalAdmin);

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => Roles(view).SetUserRole(new() { RoleId = admins.Id, UserId = WorkbenchClaims.UserIdOf(0), IsInRole = false }, TestContext.CancellationToken));

        Assert.AreEqual(1, (await Roles(view).GetMembers(admins.Id, TestContext.CancellationToken)).TotalCount);
    }
    //#if (multitenant == true)

    [TestMethod]
    public async Task ATenantsAdmin_Should_GetTheirTenantsPeopleAndGroupsOnly()
    {
        await using var asGlobalAdmin = View(plain);
        await using var asTenantAdmin = View(plain with { User = 1 });

        var everyone = (await Users(asGlobalAdmin).GetUsers(TestContext.CancellationToken)).Items;
        var elsewhere = everyone.ExceptBy((await Users(asTenantAdmin).GetUsers(TestContext.CancellationToken)).Items.Select(user => user.Id), user => user.Id).Single();

        Assert.IsFalse((await Users(asGlobalAdmin).GetClaims(elsewhere.Id, TestContext.CancellationToken)).IsInTenant);

        var groups = (await Roles(asTenantAdmin).GetRoles(TestContext.CancellationToken)).Items.Select(role => role.Name).ToArray();

        Assert.Contains(AppRoles.TenantAdmin, groups);
        Assert.IsEmpty(groups.Intersect([AppRoles.GlobalAdmin, AppRoles.Premium, AppRoles.EarlyAdopters]));
    }
    //#endif
}
