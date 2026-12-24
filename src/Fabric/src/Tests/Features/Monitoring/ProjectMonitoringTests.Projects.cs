using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Shared.Features.Identity;
using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects;
using Bit.Fabric.Tests.Features.Identity;
using Bit.Fabric.Tests.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// A team's projects and their environments (bitfabric-internal/specs/monitoring.md, Projects and environments), and
/// leaving a team ending its alerts (Alerts, Leaving a Team ends its alerts).
/// </summary>
public partial class ProjectMonitoringTests
{
    /// <summary>The app's report names its project's id, which links its environment to the team's project of that id.</summary>
    [TestMethod]
    public async Task AnEnvironment_Should_JoinTheTeamsProjectOfTheIdItsAppReports()
    {
        var bitProjectId = Guid.NewGuid();
        var customerApp = new FakeCustomerApp();
        customerApp.Report.ProjectId = bitProjectId;
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var team = (await client.GetController<ILicenseController>().GetTeams(TestContext.CancellationToken)).Single().Id;

        // The team licensed the codebase first, on the license page: a project named as bit.json names it.
        var license = await client.GetController<ILicenseController>().Issue(new() { Project = bitProjectId, Name = "Contoso", Commit = new string('a', 40), TeamId = team }, TestContext.CancellationToken);

        var environment = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        Assert.AreEqual(license.ProjectId, environment.ProjectId, "The first round moved it to the project of the id its app reports.");

        var project = (await client.GetController<IProjectsController>().GetProjects(null, TestContext.CancellationToken)).Single();
        Assert.AreEqual(license.ProjectId, project.Id, "The project the connect made for it, left empty, is gone.");
        Assert.AreEqual("Customer app", project.Name, "The name the team gave the app beats bit.json's.");
        Assert.AreEqual(bitProjectId, project.BitProjectId);
        Assert.AreEqual(ProjectLicenseKind.Licensed, project.License.Kind);
        Assert.AreEqual("Production", project.Monitorings.Single().Environment);
    }

    /// <summary>
    /// A project takes the id its app reports, a second environment joins it under its own name, and a project goes with its
    /// last environment while it holds no license.
    /// </summary>
    [TestMethod]
    public async Task AProject_Should_HaveAnEnvironmentEach_AndGoWithItsLast()
    {
        var bitProjectId = Guid.NewGuid();
        var customerApp = new FakeCustomerApp();
        customerApp.Report.ProjectId = bitProjectId;
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var monitorings = client.GetController<IMonitoringsController>();
        var projects = client.GetController<IProjectsController>();

        var production = await Connect(monitorings, customerApp, "customer.example");
        Assert.AreEqual(bitProjectId, (await projects.GetProject(production.ProjectId, null, TestContext.CancellationToken)).BitProjectId, "Its project takes the id its app reports.");

        customerApp.Address = customerApp.Server = "https://test.customer.example";
        var test = await Connect(monitorings, customerApp, "test.customer.example", production.ProjectId, "Test");

        var project = await projects.GetProject(production.ProjectId, null, TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { "Production", "Test" }, project.Monitorings.Select(environment => environment.Environment).ToArray());
        Assert.AreSequenceEqual(new[] { "Customer app", "Customer app (Test)" }, project.Monitorings.Select(environment => environment.Name).ToArray(), "Alerts and status pages call each so.");

        await projects.Rename(new() { Id = project.Id, Name = "Contoso" }, TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { "Contoso", "Contoso (Test)" }, (await projects.GetProject(project.Id, null, TestContext.CancellationToken)).Monitorings.Select(environment => environment.Name).ToArray());

        customerApp.Address = customerApp.Server = "https://staging.customer.example";
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => monitorings.StartConnect(new() { Address = "https://staging.customer.example", ProjectId = project.Id, Environment = "test" }, TestContext.CancellationToken),
            "One of each environment in a project, whatever its case.");

        await monitorings.Delete(test.Id, TestContext.CancellationToken);
        Assert.HasCount(1, (await projects.GetProject(project.Id, null, TestContext.CancellationToken)).Monitorings);

        await monitorings.Delete(production.Id, TestContext.CancellationToken);
        Assert.IsEmpty(await projects.GetProjects(null, TestContext.CancellationToken), "A project without a license goes with its last environment.");
    }

    /// <summary>
    /// The regression of bitfoundation/bitfabric#247: an app's Test, added from the page for a new project, came in as
    /// Production, then joined the team's project of the id its app reports, which already had a Production, under its
    /// host's name. Its server says which environment it is, the page starts from that, and it joins its project as Test.
    /// </summary>
    [TestMethod]
    public async Task AnAppsTest_AddedAsANewProject_Should_JoinItsProjectAsTest()
    {
        var bitProjectId = Guid.NewGuid();
        var customerApp = new FakeCustomerApp { Environment = "Production" };
        customerApp.Report.ProjectId = bitProjectId;
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var monitorings = client.GetController<IMonitoringsController>();
        var projects = client.GetController<IProjectsController>();

        var production = await Connect(monitorings, customerApp, "customer.example");

        customerApp.Address = customerApp.Server = "https://test.customer.example";
        customerApp.Environment = "Test";

        var found = await monitorings.ProbeAddress(new() { Address = "test.customer.example" }, TestContext.CancellationToken);
        Assert.AreEqual("Test", found.Environment, "Its server says which environment it is, and the page starts from that.");

        // Neither a project nor an environment from the page: what the app says decides.
        var test = await Connect(monitorings, customerApp, "test.customer.example");

        Assert.AreEqual(production.ProjectId, test.ProjectId, "It joined the project of the id its app reports.");
        var project = await projects.GetProject(production.ProjectId, null, TestContext.CancellationToken);
        Assert.AreSequenceEqual(new[] { "Production", "Test" }, project.Monitorings.Select(environment => environment.Environment).ToArray(),
            "As its app says it is, not as its host.");
    }

    /// <summary>
    /// The regression of bitfoundation/bitfabric#267: todo.bitfabric.co, added on bit AdminPanel's page as its Test, stayed in
    /// AdminPanel, since AdminPanel's Production still reported AdminPanel's id. An app whose report names another id leaves
    /// for a project of its own, named and set up as adding it as a new project would.
    /// </summary>
    [TestMethod]
    public async Task AnotherApp_AddedToAProject_Should_GetAProjectOfItsOwn()
    {
        var customerApp = new FakeCustomerApp { Environment = "Production" };
        customerApp.Report.ProjectId = Guid.NewGuid();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var monitorings = client.GetController<IMonitoringsController>();
        var projects = client.GetController<IProjectsController>();

        var admin = await Connect(monitorings, customerApp, "customer.example");

        var todoProjectId = Guid.NewGuid();
        customerApp.Address = customerApp.Server = "https://todo.customer.example";
        customerApp.AppName = "Todo";
        customerApp.Report.ProjectId = todoProjectId;

        // The page of the first project suggests the first environment it lacks.
        var todo = await Connect(monitorings, customerApp, "todo.customer.example", admin.ProjectId, "Test");

        Assert.AreNotEqual(admin.ProjectId, todo.ProjectId, "It left the project it was added to.");
        var project = await projects.GetProject(todo.ProjectId, null, TestContext.CancellationToken);
        Assert.AreEqual("Todo", project.Name, "Named as its web app manifest names the app.");
        Assert.AreEqual(todoProjectId, project.BitProjectId);
        Assert.AreEqual("Production", project.Monitorings.Single().Environment, "As its app says it is.");
        Assert.AreEqual("Todo", project.Monitorings.Single().Name);

        var first = await projects.GetProject(admin.ProjectId, null, TestContext.CancellationToken);
        Assert.AreEqual(admin.Id, first.Monitorings.Single().Id, "The first project keeps only its own environment.");
        Assert.AreNotEqual(todoProjectId, first.BitProjectId);
    }

    /// <summary>
    /// The regression of the data model review of 2026-11-26: someone who left the team kept getting its alerts. Leaving takes
    /// every route that reaches them; a route left behind from before reaches no one.
    /// </summary>
    [TestMethod]
    public async Task LeavingATeam_Should_EndItsAlerts()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var team = (await owner.GetController<ILicenseController>().GetTeams(TestContext.CancellationToken)).Single().Id;
        var environment = await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var colleagueEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var colleagueId = await JoinTeam(server, colleagueEmail, team);

        // The owner routes the alerts to the colleague too.
        var incidents = owner.GetController<IProjectIncidentsController>();
        var alertSettings = await incidents.GetAlertSettings(environment.Id, TestContext.CancellationToken);
        var ownersRoutes = alertSettings.Routes.Length;
        alertSettings.Routes = [.. alertSettings.Routes, new() { Id = Guid.NewGuid(), Step = 0, Channel = ProjectAlertChannel.Email, UserId = colleagueId }];
        alertSettings = await incidents.SaveAlertSettings(alertSettings, TestContext.CancellationToken);
        Assert.Contains(route => route.UserId == colleagueId, alertSettings.Routes);

        // The colleague leaves the team, as its page does: switched into it, with elevated access.
        await using var colleague = server.CreateAppClient();
        await colleague.AuthManager.SignIn(new() { Email = colleagueEmail, Password = TestUsers.Password }, TestContext.CancellationToken);
        Assert.IsTrue(await colleague.AuthManager.SwitchTenant(team, TestContext.CancellationToken));
        await EnterElevatedAccess(server, colleague, colleagueEmail);
        await colleague.GetController<IUserController>().LeaveTenant(team, TestContext.CancellationToken);

        Assert.DoesNotContain(route => route.UserId == colleagueId, (await incidents.GetAlertSettings(environment.Id, TestContext.CancellationToken)).Routes, "Their routes went with them.");

        // A route left behind, as one from before this change: alerts skip whoever isn't an accepted member.
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.ProjectAlertRoutes.AddAsync(new() { Id = Guid.NewGuid(), MonitoringId = environment.Id, TenantId = team, Step = 0, Channel = ProjectAlertChannel.Email, UserId = colleagueId, Culture = "en-US" }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        var sent = await incidents.SendTestAlert(environment.Id, TestContext.CancellationToken);
        Assert.HasCount(ownersRoutes, sent, "The owner's routes get it, and nothing reaches someone who left.");
    }

    /// <summary>
    /// A member the team disabled, or whose account is disabled, gets none of its alerts, and sees none of its licenses. Their
    /// routes stay, for when they are enabled again, and the team is told why they reach no one.
    /// </summary>
    [TestMethod]
    [DataRow(false, DisplayName = "Disabled in the team")]
    [DataRow(true, DisplayName = "The account is disabled")]
    public async Task ADisabledMember_Should_GetNoAlertsUntilEnabled(bool account)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var team = (await owner.GetController<ILicenseController>().GetTeams(TestContext.CancellationToken)).Single().Id;
        var environment = await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var colleagueEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        var colleagueId = await JoinTeam(server, colleagueEmail, team);
        await using var colleague = server.CreateAppClient();
        await colleague.AuthManager.SignIn(new() { Email = colleagueEmail, Password = TestUsers.Password }, TestContext.CancellationToken);
        var licenses = colleague.GetController<ILicenseController>();
        Assert.Contains(license => license.Id == team, await licenses.GetTeams(TestContext.CancellationToken), "The control: the team's licenses are theirs to see.");

        var incidents = owner.GetController<IProjectIncidentsController>();
        var alertSettings = await incidents.GetAlertSettings(environment.Id, TestContext.CancellationToken);
        var ownersRoutes = alertSettings.Routes.Length;
        alertSettings.Routes = [.. alertSettings.Routes, new() { Id = Guid.NewGuid(), Step = 0, Channel = ProjectAlertChannel.Email, UserId = colleagueId }];
        await incidents.SaveAlertSettings(alertSettings, TestContext.CancellationToken);
        Assert.HasCount(ownersRoutes + 1, await incidents.SendTestAlert(environment.Id, TestContext.CancellationToken), "The control: the colleague's route gets it too.");

        await SetDisabledOn(DateTimeOffset.UtcNow);

        Assert.HasCount(ownersRoutes, await incidents.SendTestAlert(environment.Id, TestContext.CancellationToken), "An alert reached a disabled member.");
        alertSettings = await incidents.GetAlertSettings(environment.Id, TestContext.CancellationToken);
        Assert.Contains(route => route.UserId == colleagueId, alertSettings.Routes, "Their route went.");
        Assert.IsTrue(alertSettings.Members.Single(member => member.UserId == colleagueId).IsDisabled);

        if (account is false)
        {
            Assert.DoesNotContain(license => license.Id == team, await licenses.GetTeams(TestContext.CancellationToken), "A team that disabled them still gives them its licenses.");
        }

        // Saving the others' routes keeps theirs.
        await incidents.SaveAlertSettings(alertSettings, TestContext.CancellationToken);
        await SetDisabledOn(null);

        Assert.HasCount(ownersRoutes + 1, await incidents.SendTestAlert(environment.Id, TestContext.CancellationToken), "Enabled again, they get the alerts as before.");

        async Task SetDisabledOn(DateTimeOffset? disabledOn)
        {
            await using var scope = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var changed = account
                ? await dbContext.Users.Where(user => user.Id == colleagueId).ExecuteUpdateAsync(user => user.SetProperty(u => u.DisabledOn, disabledOn), TestContext.CancellationToken)
                : await dbContext.TenantMemberships.Where(member => member.TenantId == team && member.UserId == colleagueId).ExecuteUpdateAsync(member => member.SetProperty(m => m.DisabledOn, disabledOn), TestContext.CancellationToken);

            Assert.AreEqual(1, changed);
        }
    }
    /// <summary>A member of the team, as accepting an invitation makes one (inviting asks for an elevated session this test needn't show).</summary>
    private async Task<Guid> JoinTeam(AppTestServer server, string email, Guid team)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userId = await dbContext.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync(TestContext.CancellationToken);

        await dbContext.TenantMemberships.AddAsync(new TenantMembership { Id = Guid.NewGuid(), TenantId = team, UserId = userId, AcceptedOn = DateTimeOffset.UtcNow }, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return userId;
    }

    /// <summary>The code the server emails for an elevated session, entered as the app's dialog does.</summary>
    private async Task EnterElevatedAccess(AppTestServer server, AppClient client, string email)
    {
        await client.GetController<IUserController>().SendElevatedAccessToken(TestContext.CancellationToken);

        var token = server.ApiApp.Services.GetRequiredService<EmailCaptureStore>().Captured
            .Last(captured => captured.Kind is CapturedEmailKind.ElevatedAccess && string.Equals(captured.ToEmailAddress, email, StringComparison.OrdinalIgnoreCase)).Token;

        Assert.IsNotNull(await client.AuthManager.RefreshToken(requestedBy: "test", elevatedAccessToken: token));
    }
}
