using System.Text;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Tests.Features.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// Finding an app at the address someone types, and its approval, when the app or the way to it doesn't answer as it should
/// (bitfabric-internal/specs/monitoring.md, Connecting a project).
/// </summary>
public partial class ProjectMonitoringTests
{
    private const string AuthorizationServerPath = "/.well-known/oauth-authorization-server";

    /// <summary>
    /// mycompany.com sends its visitors on to www.mycompany.com, so the app found there is the one meant. Only once, and only
    /// to where an app is: where else it leads is never told, only whether anything answers a visitor there.
    /// </summary>
    [TestMethod]
    public async Task AnAddressThatForwards_Should_FindTheAppWhereItLeads()
    {
        var customerApp = new FakeCustomerApp { Address = "https://www.customer.example", Server = "https://www.customer.example" };
        var forwarding = new FakeCustomerApp { Address = "https://customer.example", ForwardsTo = "https://www.customer.example" };
        var toForwarding = new FakeCustomerApp { Address = "https://old.example", ForwardsTo = "https://customer.example" };
        var inside = new FakeCustomerApp { Address = "https://inside.example", ForwardsTo = "https://10.0.0.5" };
        customerApp.Others.AddRange([forwarding, toForwarding, inside]);
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();

        var found = await projects.ProbeAddress(new() { Address = "customer.example" }, TestContext.CancellationToken);
        Assert.AreEqual((AddressProbeOutcome.Found, "https://www.customer.example"), (found.Outcome, found.Address));

        foreach (var (app, outcome) in new[] { (toForwarding, AddressProbeOutcome.NotFound), (inside, AddressProbeOutcome.Unreachable) })
        {
            var notFound = await projects.ProbeAddress(new() { Address = app.Address }, TestContext.CancellationToken);
            Assert.AreEqual((outcome, app.Address), (notFound.Outcome, notFound.Address));
        }

        Assert.AreEqual("https://www.customer.example", (await Connect(projects, customerApp, "customer.example")).Address, "Every round then asks for the page itself.");
    }

    /// <summary>A server that fails, or a protection in front of it, says nothing of what is there: the app is no other kind of site for it.</summary>
    [TestMethod]
    [DataRow(HttpStatusCode.ServiceUnavailable)]
    [DataRow(HttpStatusCode.Forbidden)]
    public async Task AnAppThatAnswersWithAnError_Should_NotBeCalledAnotherKindOfSite(HttpStatusCode status)
    {
        var customerApp = new FakeCustomerApp();
        customerApp.FailsAt[ProjectAddressProbe.BitAppPath] = status;
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);

        var found = await client.GetController<IMonitoringsController>().ProbeAddress(new() { Address = "customer.example" }, TestContext.CancellationToken);

        Assert.AreEqual((AddressProbeOutcome.Unreachable, "https://customer.example"), (found.Outcome, found.Address));
    }

    /// <summary>The app's pages answer and name its server, which doesn't: the server is what the page says it can't reach.</summary>
    [TestMethod]
    public async Task AServerThatDoesNotAnswer_Should_BeNamed()
    {
        var customerApp = new FakeCustomerApp { Server = "https://api.customer.example" };
        customerApp.Others.Add(new() { Address = "https://api.customer.example", Answers = false });
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);

        var found = await client.GetController<IMonitoringsController>().ProbeAddress(new() { Address = "customer.example" }, TestContext.CancellationToken);

        Assert.AreEqual((AddressProbeOutcome.Unreachable, "https://api.customer.example"), (found.Outcome, found.Address));
    }

    /// <summary>The app is found, and the address of its sign-in answers a web page as JSON.</summary>
    [TestMethod]
    public async Task ASignInThatCannotBeRead_Should_BeToldToTakeNoApprovals()
    {
        var customerApp = new FakeCustomerApp();
        customerApp.Streams[AuthorizationServerPath] = new MemoryStream(Encoding.UTF8.GetBytes("<html></html>"));
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);

        var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => client.GetController<IMonitoringsController>().StartConnect(new() { Address = "customer.example" }, TestContext.CancellationToken));

        Assert.AreEqual(nameof(AppStrings.MonitoringAppDoesNotAcceptApprovals), refusal.Key);
    }

    /// <summary>
    /// The approval is saved and used up before the first round, so a round that isn't saved, such as when someone changes the
    /// environment meanwhile, is no failed connection, and the first scans are asked for all the same.
    /// </summary>
    [TestMethod]
    public async Task AFirstRoundThatFails_Should_LeaveTheAppConnected_AndAskForItsScans()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();

        customerApp.BeforeSending = async path =>
        {
            if (path is BitFabricPaths.HealthV1)
            {
                customerApp.BeforeSending = null;
                var added = await CardOf(projects);
                await projects.SetLocations(new() { MonitoringId = added.Id, Locations = ["enam"] }, TestContext.CancellationToken);
            }
        };

        var project = await Connect(projects, customerApp, "customer.example");

        Assert.AreEqual(0, await RoundsOf(server, project.Id), "The control: the round wasn't saved.");
        Assert.AreEqual(ProjectConnectionStatus.FirstChecks, project.ConnectionStatus);
        var scans = await client.GetController<IProjectScansController>().GetScans(project.Id, TestContext.CancellationToken);
        Assert.AreEqual(5, scans.Pending.Length + scans.Latest.Length);

        await Probe(server, project.Id);
        Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus);
    }

    /// <summary>
    /// Whoever comes with someone else's approval, or their own in another of their teams, is refused and doesn't use it up;
    /// an answer from another app is refused, and so is one that comes twice.
    /// </summary>
    [TestMethod]
    public async Task AnApproval_Should_BeFinishedOnce_ByWhoeverStartedIt_InTheirTeam()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var team = (await owner.GetController<ILicenseController>().GetTeams(null, TestContext.CancellationToken)).Single().Id;

        // Of the same team, so it is only the person who differs.
        var colleagueEmail = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await JoinTeam(server, colleagueEmail, team);
        await using var colleague = server.CreateAppClient();
        await colleague.AuthManager.SignIn(new() { Email = colleagueEmail, Password = TestUsers.Password }, TestContext.CancellationToken);
        Assert.IsTrue(await colleague.AuthManager.SwitchTenant(team, TestContext.CancellationToken));

        async Task<string> Start()
        {
            var start = await owner.GetController<IMonitoringsController>().StartConnect(new() { Address = "customer.example" }, TestContext.CancellationToken);
            var authorize = QueryHelpers.ParseQuery(new Uri(start.AuthorizeUrl!).Query);
            customerApp.Challenge = authorize["code_challenge"];
            return authorize["state"]!;
        }

        Task<MonitoringDto> Finish(AppClient client, string state, string? issuer = null)
            => client.GetController<IMonitoringsController>().CompleteConnect(new() { State = state, Code = "approved", Iss = issuer ?? customerApp.Server }, TestContext.CancellationToken);

        async Task IsRefused(string reason, Task<MonitoringDto> finishing)
            => Assert.AreEqual(reason, (await Assert.ThrowsExactlyAsync<BadRequestException>(() => finishing)).Key);

        var state = await Start();
        await IsRefused(nameof(AppStrings.MonitoringApprovalStartedBySomeoneElse), Finish(colleague, state));

        var otherTeam = await owner.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}"[..20], Title = "Other team" }, TestContext.CancellationToken);
        Assert.IsTrue(await owner.AuthManager.SwitchTenant(otherTeam.Id, TestContext.CancellationToken));
        await IsRefused(nameof(AppStrings.MonitoringApprovalStartedBySomeoneElse), Finish(owner, state));

        Assert.IsTrue(await owner.AuthManager.SwitchTenant(team, TestContext.CancellationToken));
        Assert.AreEqual("https://customer.example", (await Finish(owner, state)).Address);

        await IsRefused(nameof(AppStrings.MonitoringApprovalExpired), Finish(owner, state));
        await IsRefused(nameof(AppStrings.MonitoringApprovalExpired), Finish(owner, "never-started"));
        await IsRefused(nameof(AppStrings.MonitoringApprovalFromDifferentApp), Finish(owner, await Start(), "https://other.example"));
    }

    /// <summary>The team named the environment QA; what its app runs as is what its settings said last.</summary>
    [TestMethod]
    public async Task AnAppThatMoved_Should_KeepItsEnvironmentAndHistory()
    {
        var customerApp = AppOf(Guid.NewGuid(), "https://customer.example");
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example", environment: "QA");
        var rounds = await RoundsOf(server, project.Id);

        customerApp.Address = customerApp.Server = "https://app.customer.example";
        customerApp.Others.Add(new() { Address = "https://customer.example", Answers = false });

        var found = await projects.ProbeAddress(new() { Address = "app.customer.example", MonitoringId = project.Id }, TestContext.CancellationToken);
        Assert.AreEqual((true, "QA", "https://customer.example"), (found.IsAlreadyAdded, found.WatchedEnvironment, found.WatchedAddress));

        await Connect(projects, customerApp, "app.customer.example", monitoringId: project.Id);

        var moved = await CardOf(projects);
        Assert.AreEqual((project.Id, project.ProjectId, "QA", "https://app.customer.example", ProjectConnectionStatus.Connected, ProjectHealth.Operational),
                        (moved.Id, moved.ProjectId, moved.Environment, moved.Address, moved.ConnectionStatus, moved.Health));
        Assert.AreEqual(rounds + 1, await RoundsOf(server, project.Id), "The rounds before the move are still its own.");
    }

    /// <summary>Another environment of the project is told before the approval, and another project once its report is read.</summary>
    [TestMethod]
    public async Task ReconnectingWhereAnotherAppIs_Should_BeRefused_AndMoveNothing()
    {
        var projectId = Guid.NewGuid();
        var customerApp = AppOf(projectId, "https://customer.example");
        var itsProduction = AppOf(projectId, "https://live.example", "Production");
        var anotherProject = AppOf(Guid.NewGuid(), "https://other.example");
        var connected = AppOf(projectId, "https://staging.example", "Staging");
        customerApp.Others.AddRange([itsProduction, anotherProject, connected]);
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example", environment: "Test");
        await Connect(projects, connected, "staging.example", environment: "Staging");

        async Task IsRefused(string reason, Func<Task> reconnecting)
            => Assert.AreEqual(reason, (await Assert.ThrowsExactlyAsync<BadRequestException>(reconnecting)).Key);

        await IsRefused(nameof(AppStrings.MonitoringAnotherAppAtAddress), () => projects.ProbeAddress(new() { Address = "live.example", MonitoringId = project.Id }, TestContext.CancellationToken));
        await IsRefused(nameof(AppStrings.MonitoringAddressAlreadyConnected), () => projects.ProbeAddress(new() { Address = "staging.example", MonitoringId = project.Id }, TestContext.CancellationToken));
        await IsRefused(nameof(AppStrings.MonitoringAnotherAppAtAddress), () => Connect(projects, anotherProject, "other.example", monitoringId: project.Id));

        await Probe(server, project.Id);
        var kept = (await projects.GetMonitorings(null, TestContext.CancellationToken)).Single(card => card.Id == project.Id);
        Assert.AreEqual(("https://customer.example", ProjectConnectionStatus.Connected), (kept.Address, kept.ConnectionStatus), "Its own approval still reads it.");
    }

    [TestMethod]
    public async Task ReconnectingAnotherTeamsEnvironment_Should_BeRefused()
    {
        var customerApp = AppOf(Guid.NewGuid(), "https://customer.example");
        await using var server = await StartServer(customerApp);
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var project = await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example");
        customerApp.Address = customerApp.Server = "https://app.customer.example";

        await using var stranger = await SignInWithATeamOfTheirOwn(server);
        var strangersProjects = stranger.GetController<IMonitoringsController>();

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => strangersProjects.ProbeAddress(new() { Address = "app.customer.example", MonitoringId = project.Id }, TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => strangersProjects.StartConnect(new() { Address = "app.customer.example", MonitoringId = project.Id }, TestContext.CancellationToken));
    }

    /// <summary>An app that says which project and environment it is, as every one on today's template does.</summary>
    private static FakeCustomerApp AppOf(Guid projectId, string address, string environment = "Test")
    {
        FakeCustomerApp app = new() { Address = address, Server = address, Environment = environment };
        app.Report.ProjectId = projectId;
        app.Settings.Deployment.Environment = environment;
        return app;
    }

    /// <summary>Each call makes bit Fabric's server read the address it is given.</summary>
    [TestMethod]
    public async Task LookingForApps_Should_HaveALimitPerPerson()
    {
        var customerApp = new FakeCustomerApp { ServesBitApp = false };
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        await using var someoneElse = await SignInWithATeamOfTheirOwn(server);

        async Task<int> Answered(Func<IMonitoringsController, Task> call)
        {
            var answered = await Task.WhenAll(Enumerable.Range(0, 100).Select(async _ =>
            {
                try
                {
                    await call(client.GetController<IMonitoringsController>());
                    return true;
                }
                catch (BadRequestException)
                {
                    return true;
                }
                catch (TooManyRequestsException)
                {
                    return false;
                }
            }));

            return answered.Count(wasAnswered => wasAnswered);
        }

        var found = await Answered(projects => projects.ProbeAddress(new() { Address = "customer.example" }, TestContext.CancellationToken));
        Assert.IsTrue(found is > 0 and < 100, $"{found} of 100 were answered.");

        var started = await Answered(projects => projects.StartConnect(new() { Address = "customer.example" }, TestContext.CancellationToken));
        Assert.IsLessThan(100, started);

        Assert.AreEqual(AddressProbeOutcome.NotFound, (await someoneElse.GetController<IMonitoringsController>().ProbeAddress(new() { Address = "customer.example" }, TestContext.CancellationToken)).Outcome);
    }
}
