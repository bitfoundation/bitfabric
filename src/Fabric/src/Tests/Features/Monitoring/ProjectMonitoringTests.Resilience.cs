using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Time.Testing;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// Monitoring keeps watching when the approval breaks (bitfabric-internal/specs/monitoring.md, Decisions): found when
/// Production's database was recreated and Test's monitoring of it renewed in that minute, got HTTP 500, and stopped checking
/// anything at all.
/// </summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    public async Task ARenewalTheAppFailsWithAServerError_Should_KeepWatching_NeedReconnectingOnlyAfterAnHour_AndReconnectByItself()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        // The app's database is being recreated: its token endpoint fails, as Production's answered 500 on 26 Nov.
        customerApp.ExpireAccessToken();
        customerApp.RefreshFailsWith = HttpStatusCode.InternalServerError;

        await ProbeAt(server, project.Id, start);
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, "A server error may pass: no reconnecting yet.");
        Assert.AreEqual(ProjectHealth.Operational, card.Health, "Its public /health says it is up.");
        Assert.AreEqual(ProjectProbeOutcome.PublicHealth, await LastOutcome(server, project.Id));

        await ProbeAt(server, project.Id, start.AddMinutes(45));
        Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus, "Still within the hour.");

        await ProbeAt(server, project.Id, start.AddMinutes(61));
        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus, "An hour of it is worth telling.");
        Assert.Contains("HTTP 500", card.ConnectionProblem!);
        Assert.AreEqual(ProjectHealth.Operational, card.Health, "It is still watched.");

        // The app is back. The token is tried again every 15 minutes, not every minute.
        customerApp.RefreshFailsWith = null;
        var refreshes = customerApp.RefreshCount;

        await ProbeAt(server, project.Id, start.AddMinutes(70));
        Assert.AreEqual(refreshes, customerApp.RefreshCount, "Not due yet.");
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, (await CardOf(projects)).ConnectionStatus);

        await ProbeAt(server, project.Id, start.AddMinutes(77));
        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, "A report read with the token connects it again, with no click.");
        Assert.IsNull(card.ConnectionProblem);
        Assert.AreEqual(ProjectProbeOutcome.Read, await LastOutcome(server, project.Id));
    }

    /// <summary>
    /// The app replaces the refresh token as it answers a renewal, so the renewed one is saved by itself and doesn't wait for
    /// the round's own save, which is refused here: someone on the team saves the locations while the round reads the report.
    /// </summary>
    [TestMethod]
    public async Task ARenewedToken_Should_BeKept_WhenTheRoundIsNotSaved()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");

        customerApp.ExpireAccessToken();
        customerApp.BeforeSending = async path =>
        {
            if (path is BitFabricPaths.HealthV1 && customerApp.RefreshCount is 1)
            {
                customerApp.BeforeSending = null;
                await projects.SetLocations(new() { MonitoringId = project.Id, Locations = ["enam"] }, TestContext.CancellationToken);
            }
        };
        await Assert.ThrowsExactlyAsync<ConflictException>(() => Probe(server, project.Id));

        await TheNextRenewalWorks(server, projects, customerApp, project.Id);
    }

    /// <summary>As above, when a deployment of bit Fabric itself stops its server while the app answers a renewal.</summary>
    [TestMethod]
    public async Task ARenewedToken_Should_BeKept_WhenTheServerStopsMeanwhile()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");

        using var stopping = new CancellationTokenSource();
        customerApp.ExpireAccessToken();
        customerApp.BeforeSending = async path =>
        {
            if (path is "/oauth/token")
            {
                customerApp.BeforeSending = null;
                await stopping.CancelAsync();
            }
        };
        await Assert.ThrowsAsync<OperationCanceledException>(() => Probe(server, project.Id, stopping.Token));

        await TheNextRenewalWorks(server, projects, customerApp, project.Id);
    }

    /// <summary>
    /// The settings are read with the token the round read the report with, also when that enters its last minute in between.
    /// Settings that can't be read are asked for in the next round again.
    /// </summary>
    [TestMethod]
    public async Task SettingsThatCannotBeRead_Should_LeaveTheApprovalAsItIs()
    {
        var customerApp = new FakeCustomerApp { SettingsFailWith = HttpStatusCode.InternalServerError };
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var expiresAt = await scope.ServiceProvider.GetRequiredService<AppDbContext>().ProjectConnections.IgnoreQueryFilters()
            .Where(connection => connection.MonitoringId == project.Id).Select(connection => connection.AccessTokenExpiresAt).SingleAsync(TestContext.CancellationToken);

        var clock = new FakeTimeProvider(expiresAt.AddSeconds(-61));
        customerApp.BeforeSending = path =>
        {
            if (path is BitFabricPaths.HealthV1)
            {
                clock.Advance(TimeSpan.FromSeconds(2));
            }

            return Task.CompletedTask;
        };
        await ProbeBy(server, project.Id, clock);

        clock.Advance(TimeSpan.FromMinutes(1));
        await ProbeBy(server, project.Id, clock);

        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, card.ConnectionProblem);
        Assert.AreEqual(1, customerApp.RefreshCount);
    }

    private async Task TheNextRenewalWorks(AppTestServer server, IMonitoringsController projects, FakeCustomerApp customerApp, Guid monitoringId)
    {
        Assert.AreEqual(1, customerApp.RefreshCount, "The round renewed the token.");

        customerApp.ExpireAccessToken();
        await Probe(server, monitoringId);

        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, card.ConnectionProblem);
        Assert.AreEqual(2, customerApp.RefreshCount);
    }

    /// <summary>A round whose token ages by <paramref name="clock"/> too (See ProbeAt, whose token keeps the real time).</summary>
    private async Task ProbeBy(AppTestServer server, Guid monitoringId, TimeProvider clock)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var oauthClient = ActivatorUtilities.CreateInstance<MonitoringOAuthClient>(scope.ServiceProvider, clock);
        await ActivatorUtilities.CreateInstance<ProjectProber>(scope.ServiceProvider, clock, oauthClient).Probe(monitoringId, TestContext.CancellationToken);
    }

    /// <summary>
    /// The time limit of a request holds for the body too, not only for the headers. A round reads these documents once a day.
    /// </summary>
    [TestMethod]
    [DataRow("/.well-known/bit-app/v1.json")]
    [DataRow("/manifest.json")]
    [DataRow("/icon.png")]
    public async Task ABodyThatDoesNotEnd_Should_EndWithTheRequestsTimeLimit(string path)
    {
        var customerApp = new FakeCustomerApp();
        customerApp.ManifestIcons.Add(new() { ["src"] = "/icon.png", ["sizes"] = "192x192", ["type"] = "image/png" });
        await using var server = await StartServer(customerApp, configure: configuration => configuration["Monitoring:RequestTimeout"] = "00:00:02");
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        customerApp.EndlessPaths.Add(path);
        customerApp.Requested.Clear();

        using var givingUp = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        var round = ProbeAt(server, project.Id, DateTimeOffset.UtcNow.AddDays(1).AddMinutes(1), givingUp.Token);
        var cameBack = await Task.WhenAny(round, Task.Delay(TimeSpan.FromSeconds(20), TestContext.CancellationToken)) == round;
        await givingUp.CancelAsync();

        Assert.IsTrue(cameBack, "The round ends soon after the 2 seconds a request may take.");
        await round;
        Assert.Contains($"https://customer.example{path}", customerApp.Requested);
    }

    [TestMethod]
    public async Task AnAppDownWhileItNeedsReconnecting_Should_StillOpenAnIncident_AndCloseIt()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var incidents = client.GetController<IProjectIncidentsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        customerApp.Revoke();
        await ProbeAt(server, project.Id, start);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, (await CardOf(projects)).ConnectionStatus, "A refusal of the app's own needs reconnecting at once.");

        // Its public /health answers 503 Unhealthy, twice in a row.
        customerApp.Fail("AppDbContext", "The database didn't answer.");
        await ProbeAt(server, project.Id, start.AddMinutes(1));
        await ProbeAt(server, project.Id, start.AddMinutes(2));

        var card = await CardOf(projects);
        Assert.AreEqual(ProjectHealth.Down, card.Health);
        Assert.IsNotNull(card.OngoingIncident, "Uptime and incidents go on without the report.");
        Assert.IsNull((await incidents.GetIncidents(project.Id, TestContext.CancellationToken)).Single().EndedAt);

        customerApp.Recover("AppDbContext");
        await ProbeAt(server, project.Id, start.AddMinutes(3));
        await ProbeAt(server, project.Id, start.AddMinutes(4));

        Assert.IsNotNull((await incidents.GetIncidents(project.Id, TestContext.CancellationToken)).Single().EndedAt, "Healthy twice in a row closes it.");
        Assert.AreEqual(ProjectHealth.Operational, (await CardOf(projects)).Health);
    }

    /// <summary>
    /// The demos' false incident (bitfabric-internal/specs/monitoring.md, Decisions, 2026-11-28 and 2026-11-29): a part failed,
    /// then the report couldn't be read, and the incident stayed open for over a day, as the public /health that stood in
    /// answered Degraded for parts that only missed their settings. The template now reports an optional one Healthy, so
    /// /health is Healthy once the part recovers and the incident closes. One whose missing settings must not go unnoticed,
    /// such as SMS, still keeps /health Degraded, and the incident open until it is configured.
    /// </summary>
    [TestMethod]
    public async Task APartsIncident_Should_CloseWhileItNeedsReconnecting_OnceHealthIsHealthy_ThoughAnOptionalPartMissesItsSettings()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var incidents = client.GetController<IProjectIncidentsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        customerApp.Fail("paymentGateway", "The gateway answered 502.");
        await ProbeAt(server, project.Id, start);
        await ProbeAt(server, project.Id, start.AddMinutes(1));
        Assert.IsNull((await incidents.GetIncidents(project.Id, TestContext.CancellationToken)).Single().EndedAt);

        customerApp.Revoke();
        await ProbeAt(server, project.Id, start.AddMinutes(2));
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, (await CardOf(projects)).ConnectionStatus);

        // The gateway is back, while SMS, which must not go unnoticed, misses its settings: /health stays Degraded.
        customerApp.Recover("paymentGateway");
        customerApp.Report.Entries["sms"] = new() { Status = HealthCheckStatus.Degraded, FailureStatus = HealthCheckStatus.Degraded, Description = "Sms is not configured. Configure it, or remove the code that uses it.", Tags = ["category:Messaging", "notConfigured"], Category = "Messaging", Title = "SMS", IconName = "CellPhone", IsNotConfigured = true };
        customerApp.Report.Status = HealthCheckStatus.Degraded;
        await ProbeAt(server, project.Id, start.AddMinutes(3));
        await ProbeAt(server, project.Id, start.AddMinutes(4));
        Assert.IsNull((await incidents.GetIncidents(project.Id, TestContext.CancellationToken)).Single().EndedAt, "Degraded /health can't tell whether the part still fails.");

        // SMS is configured. Google sign-in still misses its settings, which leaves /health Healthy.
        customerApp.Report.Entries.Remove("sms");
        customerApp.Report.Status = customerApp.Report.Entries.Values.Min(entry => entry.Status);
        Assert.AreEqual(HealthCheckStatus.Healthy, customerApp.Report.Status);
        Assert.IsTrue(customerApp.Report.Entries["googleSignIn"].IsNotConfigured);
        await ProbeAt(server, project.Id, start.AddMinutes(5));
        await ProbeAt(server, project.Id, start.AddMinutes(6));

        Assert.IsNotNull((await incidents.GetIncidents(project.Id, TestContext.CancellationToken)).Single().EndedAt, "Healthy twice in a row closes it.");
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, (await CardOf(projects)).ConnectionStatus);
    }

    [TestMethod]
    public async Task AReportThatIsGone_Should_NeedReconnectingAfterAnHour_AndSaySo()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        // A developer removed the code behind /bitfabric/v1/health, or a deployment is on its way.
        customerApp.ServesHealthz = false;

        await ProbeAt(server, project.Id, start);
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, "A 404 may be a deployment on its way.");
        Assert.AreEqual(ProjectHealth.Operational, card.Health, "A missing report is no outage: /health says it is up.");
        Assert.IsNull(card.OngoingIncident);

        await ProbeAt(server, project.Id, start.AddMinutes(61));
        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus);
        Assert.AreEqual(ProjectConnectionProblems.Describe(ProjectConnectionProblems.ReportGone, CultureInfo.GetCultureInfo("en")), card.ConnectionProblem);
    }

    [TestMethod]
    public async Task AReportThatFailsWhileTheAppIsUp_Should_KeepItOperational_AndSaySoAfterAnHour()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        // A developer broke the code behind /bitfabric/v1/health: it answers 500, while the app and its /health are fine.
        customerApp.HealthzFailsWith = HttpStatusCode.InternalServerError;

        await ProbeAt(server, project.Id, start);
        await ProbeAt(server, project.Id, start.AddMinutes(1));
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectHealth.Operational, card.Health, "A broken report is no outage: /health says the app is up.");
        Assert.IsNull(card.OngoingIncident);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, "It may be a deployment on its way.");
        Assert.AreEqual(ProjectProbeOutcome.PublicHealth, await LastOutcome(server, project.Id));

        await ProbeAt(server, project.Id, start.AddMinutes(61));
        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus, "An hour of it is worth telling.");
        Assert.AreEqual(ProjectConnectionProblems.Describe(ProjectConnectionProblems.Of(ProjectConnectionProblems.ReportFailing, "HTTP 500"), CultureInfo.GetCultureInfo("en")), card.ConnectionProblem);

        var prompt = await projects.GetTroubleshootPrompt(project.Id, TestContext.CancellationToken);
        Assert.Contains("`/bitfabric/v1/health` has failed", prompt.Prompt!, "The guidance for a broken report.");

        // Fixed: the next try of the token reads the report and connects it again.
        customerApp.HealthzFailsWith = null;
        await ProbeAt(server, project.Id, start.AddMinutes(77));
        Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus);
        Assert.AreEqual(ProjectProbeOutcome.Read, await LastOutcome(server, project.Id));
    }

    [TestMethod]
    public async Task AServerThatFailsAltogether_Should_BeDown_AndLeaveTheConnectionAlone()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        // The proxy in front of a server that is down: 502 for the report and for /health alike.
        customerApp.HealthzFailsWith = HttpStatusCode.BadGateway;
        customerApp.HealthFailsWith = HttpStatusCode.BadGateway;

        await ProbeAt(server, project.Id, start);
        await ProbeAt(server, project.Id, start.AddMinutes(1));
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectHealth.Down, card.Health);
        Assert.IsNotNull(card.OngoingIncident);
        Assert.AreEqual(ProjectProbeOutcome.BadResponse, await LastOutcome(server, project.Id));

        await ProbeAt(server, project.Id, start.AddMinutes(61));
        Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus, "An outage says nothing of the approval.");
    }

    /// <summary>
    /// bit Fabric's Test watching its own Production, 2026-11-29: its approval could no longer be read, and since the home page
    /// and public /health still said Healthy, the environment's pill under the project's name showed the same plain green dot
    /// as a connected one. Here the app takes its approval back while it keeps working, then the team disconnects it, and the
    /// project's page, rendered against the server as the team's member sees it, says so on the pill each time.
    /// </summary>
    [TestMethod]
    public async Task AnEnvironmentWhoseApprovalBroke_Should_SayOnItsPillThatItNeedsReconnecting_ThoughItsHealthSaysItWorks()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var monitorings = client.GetController<IMonitoringsController>();
        var project = await Connect(monitorings, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        await ProbeAt(server, project.Id, start);

        // The page signs in as the team's member: the app's own clients of the api read the tokens its storage keeps.
        await using var ctx = server.CreateBunitContext();
        var storage = ctx.Services.GetRequiredService<IStorageService>();
        foreach (var key in new[] { "access_token", "refresh_token" })
        {
            await storage.SetItem(key, await client.Services.GetRequiredService<IStorageService>().GetItem(key));
        }

        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<Bit.Fabric.Client.Core.Components.Pages.Monitoring.ProjectPage>(page => page.Add(p => p.ProjectId, project.ProjectId)));

        cut.WaitForAssertion(() => Assert.AreEqual("tone-ok", ProjectEnvironmentsTests.ToneOf(cut.Find("nav.environments .environment"))));
        Assert.IsNull(ProjectEnvironmentsTests.ConnectionOf(cut.Find("nav.environments .environment")), "Connected: nothing to say of it.");

        // The app takes its approval back, as when its data is reset: its home page and public /health still say Healthy.
        customerApp.Revoke();
        await ProbeAt(server, project.Id, start.AddMinutes(1));

        var card = await CardOf(monitorings);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus);
        Assert.AreEqual(ProjectHealth.Operational, card.Health, "A broken approval doesn't make it Degraded.");

        cut.FindAll(".head-actions button").Single(button => button.TextContent.Contains("Refresh")).Click();
        cut.WaitForAssertion(() => Assert.AreEqual("Needs reconnecting", ProjectEnvironmentsTests.ConnectionOf(cut.Find("nav.environments .environment")),
            "Unlike a connected one, its pill says it needs reconnecting."));
        Assert.AreEqual("tone-ok", ProjectEnvironmentsTests.ToneOf(cut.Find("nav.environments .environment")), "Its health still shows.");

        await monitorings.Disconnect(project.Id, TestContext.CancellationToken);

        cut.FindAll(".head-actions button").Single(button => button.TextContent.Contains("Refresh")).Click();
        cut.WaitForAssertion(() => Assert.AreEqual("Disconnected", ProjectEnvironmentsTests.ConnectionOf(cut.Find("nav.environments .environment"))));
        Assert.AreEqual("tone-nodata", ProjectEnvironmentsTests.ToneOf(cut.Find("nav.environments .environment")), "Nothing checks it anymore.");
    }

    [TestMethod]
    public async Task TheTroubleshootPrompt_Should_FitTheEnvironment_InEnglish()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");

        customerApp.Fail("smtp", "The mail server didn't answer within 5 s.");
        await Probe(server, project.Id);

        var app = await projects.GetTroubleshootPrompt(project.Id, TestContext.CancellationToken);
        Assert.AreEqual(TroubleshootPromptKind.App, app.Kind);
        Assert.Contains("https://customer.example", app.Prompt!);
        Assert.Contains("(`smtp`): Degraded", app.Prompt!, "The part that fails, by the app's own key.");
        Assert.Contains("dev-mcp-production", app.Prompt!, "The environment's own dev MCP.");
        Assert.Contains("troubleshoot", app.Prompt!);

        var issuedToken = customerApp.AccessToken!;
        customerApp.Revoke();
        await Probe(server, project.Id);

        var connection = await projects.GetTroubleshootPrompt(project.Id, TestContext.CancellationToken);
        Assert.AreEqual(TroubleshootPromptKind.Connection, connection.Kind);
        Assert.Contains("new password", connection.Prompt!, "The app's own reason.");
        Assert.Contains("https://customer.example/.well-known/oauth-protected-resource/bitfabric", connection.Prompt!);
        Assert.Contains("https://customer.example/oauth/token", connection.Prompt!);
        Assert.Contains("Reconnect", connection.Prompt!);
        Assert.DoesNotContain(issuedToken, connection.Prompt!, "Never a token.");
    }

    private async Task<MonitoringDto> CardOf(IMonitoringsController projects)
        => (await projects.GetMonitorings(null, TestContext.CancellationToken)).Single();

    private async Task<ProjectProbeOutcome> LastOutcome(AppTestServer server, Guid monitoringId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ProjectProbes.IgnoreQueryFilters()
            .Where(probe => probe.MonitoringId == monitoringId && probe.Colo == null)
            .OrderByDescending(probe => probe.At)
            .Select(probe => probe.Outcome)
            .FirstAsync(TestContext.CancellationToken);
    }
}
