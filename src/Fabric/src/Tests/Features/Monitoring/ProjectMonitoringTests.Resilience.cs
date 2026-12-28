using Bit.Fabric.Server.Api.Features.Monitoring;
using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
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

        customerApp.Report.ApplicationVersion = "1.0.1+bbbb222";
        customerApp.Report.StartedAt = DateTimeOffset.UtcNow;
        customerApp.Requested.Clear();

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

        Assert.Contains($"https://customer.example{BitFabricPaths.SettingsV1}", customerApp.Requested);

        clock.Advance(TimeSpan.FromMinutes(1));
        await ProbeBy(server, project.Id, clock);

        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, card.ConnectionProblem);
        Assert.AreEqual(1, customerApp.RefreshCount);
    }

    /// <summary>An app that has no settings to give, or can't give them, is asked for them once a day, as for its icon.</summary>
    [TestMethod]
    public async Task SettingsThatCannotBeRead_Should_BeAskedForOnceADay()
    {
        var customerApp = new FakeCustomerApp { SettingsFailWith = HttpStatusCode.NotFound };
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);
        int Asked() => customerApp.Requested.Count(url => url.EndsWith(BitFabricPaths.SettingsV1, StringComparison.Ordinal));

        Assert.AreEqual(1, Asked(), "The first round asks.");

        await ProbeAt(server, project.Id, start);
        await ProbeAt(server, project.Id, start.AddMinutes(1));
        Assert.AreEqual(1, Asked());

        customerApp.SettingsFailWith = null;
        await ProbeAt(server, project.Id, start.AddDays(1));
        Assert.AreEqual(2, Asked());
        Assert.IsNotNull((await StoredSettings(server, project.Id)).Settings);
    }

    /// <summary>
    /// When a customer asks about a renewal that failed last night, the reason stored with the environment is gone, since a
    /// later one went well. The log keeps what the app answered, or why it didn't, and never a token.
    /// </summary>
    [TestMethod]
    public async Task AFailedRenewal_Should_LeaveATraceInTheLog()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");
        using var log = new RenewalsLog();
        server.ApiApp.Services.GetRequiredService<ILoggerFactory>().AddProvider(log);

        customerApp.ExpireAccessToken();
        customerApp.BeforeSending = path => path is "/oauth/token"
            ? throw new HttpRequestException(HttpRequestError.SecureConnectionError, "The certificate has expired.")
            : Task.CompletedTask;
        await Probe(server, project.Id);

        var (level, line, exception) = log.Written.Single();
        Assert.AreEqual(LogLevel.Warning, level, "Production keeps nothing below it.");
        Assert.Contains($"{project.Id}", line);
        Assert.Contains("https://customer.example/oauth/token", line);
        Assert.IsNotNull(exception);
        Assert.AreEqual("The certificate has expired.", exception.Message);

        customerApp.BeforeSending = null;
        customerApp.Revoke();
        await Probe(server, project.Id);

        Assert.HasCount(2, log.Written);
        Assert.Contains("invalid_grant", log.Written[1].Line);
        Assert.Contains("such as a new password", log.Written[1].Line);
        Assert.DoesNotContain(written => written.Line.Contains("access-") || written.Line.Contains("refresh-"), log.Written, "The stand-in's tokens begin so.");
    }

    /// <summary>
    /// The keys the stored tokens are protected with are gone, as after a new certificate's key ring: no renewal brings the
    /// approval back, so the team is asked to reconnect, and the app is watched meanwhile.
    /// </summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task TokensThatCannotBeUnprotected_Should_NeedReconnecting_AndKeepWatching(bool hasExpired)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");

        var unreadable = new EphemeralDataProtectionProvider().CreateProtector("Bit.Fabric.Monitoring.Tokens").Protect("a token");
        var expiresAt = DateTimeOffset.UtcNow.AddHours(hasExpired ? -1 : 1);
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().ProjectConnections.IgnoreQueryFilters()
                .Where(connection => connection.MonitoringId == project.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(connection => connection.ProtectedAccessToken, unreadable)
                                                      .SetProperty(connection => connection.ProtectedRefreshToken, unreadable)
                                                      .SetProperty(connection => connection.AccessTokenExpiresAt, expiresAt), TestContext.CancellationToken);
        }

        await Probe(server, project.Id);

        Assert.AreEqual(ProjectProbeOutcome.PublicHealth, await LastOutcome(server, project.Id));
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectHealth.Operational, card.Health);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus);
        Assert.AreEqual(ProjectConnectionProblems.Describe(ProjectConnectionProblems.ApprovalExpired, CultureInfo.GetCultureInfo("en")), card.ConnectionProblem);
        Assert.IsTrue(await ToldThatTheConnectionIsLost(server, project.Id));
    }

    /// <summary>
    /// What the app says when the approval no longer works: some answers end it at once, some may pass and count only after
    /// an hour. Either way the team hears of it once it needs reconnecting, not before, with the reason.
    /// </summary>
    [TestMethod]
    [DataRow("the report: 403", ProjectConnectionProblems.ApproverLostAccess, true)]
    [DataRow("the report: 401, to a renewed token too", ProjectConnectionProblems.Refused, true)]
    [DataRow("the renewal: invalid_client", $"{ProjectConnectionProblems.RenewRefused}:invalid_client", true)]
    [DataRow("the renewal: invalid_grant", $"{ProjectConnectionProblems.NoLongerAccepted}:The user's security changed since the approval, such as a new password.", true)]
    [DataRow("the renewal: no answer in time", $"{ProjectConnectionProblems.ServerError}:timeout", false)]
    [DataRow("the report: 404", ProjectConnectionProblems.ReportGone, false)]
    public async Task AnApprovalThatNoLongerWorks_Should_BeToldToTheTeam_WithItsReason(string answer, string problem, bool atOnce)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        switch (answer)
        {
            case "the report: 403":
                customerApp.ApproverLostAccess = true;
                break;
            case "the report: 401, to a renewed token too":
                customerApp.HealthzFailsWith = HttpStatusCode.Unauthorized;
                break;
            case "the report: 404":
                customerApp.ServesHealthz = false;
                break;
            case "the renewal: no answer in time":
                customerApp.ExpireAccessToken();
                customerApp.BeforeSending = path => path is "/oauth/token" ? throw new TaskCanceledException() : Task.CompletedTask;
                break;
            default:
                customerApp.Revoke();
                customerApp.RefreshError = answer.Split(' ')[^1];
                break;
        }

        await ProbeAt(server, project.Id, start);

        if (atOnce is false)
        {
            Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus, "It may pass.");
            Assert.IsFalse(await ToldThatTheConnectionIsLost(server, project.Id));

            await ProbeAt(server, project.Id, start.AddMinutes(61));
        }

        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus);
        Assert.AreEqual(ProjectConnectionProblems.Describe(problem, CultureInfo.GetCultureInfo("en")), card.ConnectionProblem);
        Assert.IsTrue(await ToldThatTheConnectionIsLost(server, project.Id));
    }

    /// <summary>What the OAuth client logs, from when it is added to the server's loggers on.</summary>
    private sealed class RenewalsLog : ILoggerProvider, ILogger
    {
        public List<(LogLevel Level, string Line, Exception? Exception)> Written { get; } = [];

        public ILogger CreateLogger(string categoryName)
            => categoryName == typeof(MonitoringOAuthClient).FullName ? this : Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Written.Add((logLevel, formatter(state, exception), exception));

        public void Dispose() { }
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

    /// <summary>
    /// A minute's checks may overlap the next, so an app that takes longer than its minute delays only itself: the next run
    /// checks the others, and leaves this one to the round that is on its way.
    /// <c>DoNotParallelize</c>: the job checks every project in the database all tests share.
    /// </summary>
    [TestMethod, DoNotParallelize]
    public async Task ASlowApp_Should_NotDelayTheOthersNextCheck()
    {
        var slowApp = new FakeCustomerApp { Address = "https://slow.example", Server = "https://slow.example" };
        var customerApp = new FakeCustomerApp { Others = { slowApp } };
        await using var server = await StartServer(customerApp, configure: configuration => configuration["Monitoring:RoundSpread"] = "00:00:00");
        await using var client = await SignInWithATeamOfTheirOwn(server);
        await using var slowClient = await SignInWithATeamOfTheirOwn(server);
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var slowProject = await Connect(slowClient.GetController<IMonitoringsController>(), slowApp, "slow.example");
        var (rounds, slowRounds) = (await RoundsOf(server, project.Id), await RoundsOf(server, slowProject.Id));

        var asked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var answer = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        slowApp.BeforeSending = async _ =>
        {
            asked.TrySetResult();
            await answer.Task;
        };

        var jobs = server.ApiApp.Services.GetRequiredService<Hangfire.IBackgroundJobClient>();
        var first = Hangfire.BackgroundJobClientExtensions.Enqueue<ProjectProbeJobRunner>(jobs, job => job.ProbeAll(CancellationToken.None));

        try
        {
            await asked.Task.WaitAsync(TimeSpan.FromSeconds(30), TestContext.CancellationToken);
            Assert.IsTrue(await RoundsReach(rounds + 1), "The first run checked the other app.");

            Hangfire.BackgroundJobClientExtensions.Enqueue<ProjectProbeJobRunner>(jobs, job => job.ProbeAll(CancellationToken.None));

            Assert.IsTrue(await RoundsReach(rounds + 2), "The next run checked it too, while the slow one still hadn't answered.");
            Assert.AreEqual(slowRounds, await RoundsOf(server, slowProject.Id), "The slow app's round is still on its way.");
        }
        finally
        {
            slowApp.BeforeSending = null;
            answer.SetResult();
        }

        await server.WaitForBackgroundJobToSucceed(first, TestContext.CancellationToken);
        Assert.AreEqual(slowRounds + 1, await RoundsOf(server, slowProject.Id), "The next run left the slow app to the round on its way.");

        async Task<bool> RoundsReach(int count)
        {
            for (var until = DateTimeOffset.UtcNow.AddSeconds(20); DateTimeOffset.UtcNow < until; await Task.Delay(200, TestContext.CancellationToken))
            {
                if (await RoundsOf(server, project.Id) >= count)
                    return true;
            }

            return false;
        }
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

    /// <summary>
    /// In an app of one deployment a missing address answers a redirect to its not-found page instead of a 404, for the
    /// report and for the token endpoint alike.
    /// </summary>
    [TestMethod]
    [DataRow(BitFabricPaths.HealthV1, HttpStatusCode.Found)]
    [DataRow("/oauth/token", HttpStatusCode.Found)]
    [DataRow("/oauth/token", HttpStatusCode.NotFound)]
    public async Task AReportOrTokenEndpointThatIsGone_Should_BeToldSo_WhateverTheAppAnswersInItsPlace(string path, HttpStatusCode answer)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        if (path is BitFabricPaths.HealthV1)
        {
            customerApp.HealthzFailsWith = answer;
        }
        else
        {
            customerApp.ExpireAccessToken();
            customerApp.RefreshFailsWith = answer;
        }

        await ProbeAt(server, project.Id, start);
        Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus, "It may be a deployment on its way.");

        await ProbeAt(server, project.Id, start.AddMinutes(61));
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus);
        Assert.AreEqual(ProjectConnectionProblems.Describe(ProjectConnectionProblems.ReportGone, CultureInfo.GetCultureInfo("en")), card.ConnectionProblem);
    }

    /// <summary>
    /// A firewall in front of the app that blocks or challenges bit Fabric's server answers 403 too, with a page of its own,
    /// which says nothing of whoever approved it. The app's own 403 has none.
    /// </summary>
    [TestMethod]
    public async Task A403_Should_BeTheApproversOnlyWhenItIsTheAppsOwn()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        customerApp.HealthzFailsWith = HttpStatusCode.Forbidden;
        await ProbeAt(server, project.Id, start);
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, card.ConnectionProblem);

        await ProbeAt(server, project.Id, start.AddMinutes(61));
        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus, "One that stays is told as any other failure of the report.");
        Assert.Contains("HTTP 403", card.ConnectionProblem!);

        customerApp.HealthzFailsWith = null;
        await ProbeAt(server, project.Id, start.AddMinutes(77));
        Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus);

        customerApp.ApproverLostAccess = true;
        await ProbeAt(server, project.Id, start.AddMinutes(78));
        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, card.ConnectionStatus, "The app's own answer is told at once.");
        Assert.AreEqual(ProjectConnectionProblems.Describe(ProjectConnectionProblems.ApproverLostAccess, CultureInfo.GetCultureInfo("en")), card.ConnectionProblem);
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
    [DataRow(HttpStatusCode.BadGateway)]
    [DataRow(HttpStatusCode.ServiceUnavailable)]
    [DataRow(null)]
    public async Task AServerThatFailsAltogether_Should_BeDown_AndLeaveTheConnectionAlone(HttpStatusCode? status)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(1));

        // The proxy in front of a server that is down: its page for the report, /health and the token endpoint alike.
        customerApp.HealthzFailsWith = customerApp.HealthFailsWith = customerApp.RefreshFailsWith = status;
        customerApp.Answers = status is not null;

        await ProbeBy(server, project.Id, clock);
        clock.Advance(TimeSpan.FromMinutes(1));
        await ProbeBy(server, project.Id, clock);
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectHealth.Down, card.Health);
        Assert.IsNotNull(card.OngoingIncident);

        // The token has run out, so from here on the renewal is what fails.
        clock.Advance(TimeSpan.FromMinutes(5));
        await ProbeBy(server, project.Id, clock);
        clock.Advance(TimeSpan.FromMinutes(61));
        await ProbeBy(server, project.Id, clock);

        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, $"An outage says nothing of the approval. {card.ConnectionProblem}");
        Assert.IsFalse(await ToldThatTheConnectionIsLost(server, project.Id));
        Assert.AreEqual(status is null ? ProjectProbeOutcome.Unreachable : ProjectProbeOutcome.BadResponse, await LastOutcome(server, project.Id));
    }

    /// <summary>
    /// An app whose database is down answers its public /health itself, Unhealthy, while its report and its token endpoint
    /// fail. That is an outage as well: the team has its incident, and approving again would change nothing.
    /// </summary>
    [TestMethod]
    public async Task AnAppThatSaysItIsUnhealthy_Should_BeDown_AndLeaveTheConnectionAlone()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        customerApp.Fail("AppDbContext", "The database didn't answer.");
        customerApp.RefreshFailsWith = HttpStatusCode.InternalServerError;
        customerApp.ExpireAccessToken();

        await ProbeAt(server, project.Id, start);
        await ProbeAt(server, project.Id, start.AddMinutes(61));
        var card = await CardOf(projects);
        Assert.AreEqual(ProjectHealth.Down, card.Health);
        Assert.AreEqual(ProjectProbeOutcome.PublicHealth, await LastOutcome(server, project.Id));
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, $"The renewal failed. {card.ConnectionProblem}");

        // While the token is still good, the report fails instead.
        customerApp.HealthzFailsWith = HttpStatusCode.InternalServerError;
        await ProbeAt(server, project.Id, start.AddMinutes(62));
        await ProbeAt(server, project.Id, start.AddMinutes(123));
        card = await CardOf(projects);
        Assert.AreEqual(ProjectConnectionStatus.Connected, card.ConnectionStatus, $"The report failed. {card.ConnectionProblem}");
        Assert.IsFalse(await ToldThatTheConnectionIsLost(server, project.Id));
    }

    /// <summary>The hour is one of nothing but a failing report: an outage in between begins it anew.</summary>
    [TestMethod]
    public async Task AReportThatFailsBeforeAndAfterAnOutage_Should_NotHaveFailedForAnHour()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddMinutes(1);

        customerApp.HealthzFailsWith = HttpStatusCode.InternalServerError;
        await ProbeAt(server, project.Id, start);

        customerApp.HealthFailsWith = HttpStatusCode.BadGateway;
        await ProbeAt(server, project.Id, start.AddMinutes(1));
        await ProbeAt(server, project.Id, start.AddMinutes(60));

        customerApp.HealthFailsWith = null;
        await ProbeAt(server, project.Id, start.AddMinutes(61));
        Assert.AreEqual(ProjectConnectionStatus.Connected, (await CardOf(projects)).ConnectionStatus);

        await ProbeAt(server, project.Id, start.AddMinutes(122));
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, (await CardOf(projects)).ConnectionStatus, "An hour since the outage is one.");
    }

    /// <summary>Someone approves again while the report still fails: the new approval has an hour of its own, and no one is asked for another at once.</summary>
    [TestMethod]
    public async Task ANewApproval_Should_HaveAnHourOfItsOwn()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var project = await Connect(projects, customerApp, "customer.example");
        var start = DateTimeOffset.UtcNow.AddHours(-2);

        customerApp.HealthzFailsWith = HttpStatusCode.InternalServerError;
        await ProbeAt(server, project.Id, start);
        await ProbeAt(server, project.Id, start.AddMinutes(61));
        Assert.AreEqual(ProjectConnectionStatus.ReconnectNeeded, (await CardOf(projects)).ConnectionStatus);

        var reconnected = await Connect(projects, customerApp, "customer.example");
        Assert.AreEqual(ProjectConnectionStatus.FirstChecks, reconnected.ConnectionStatus, reconnected.ConnectionProblem);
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

    private async Task<bool> ToldThatTheConnectionIsLost(AppTestServer server, Guid monitoringId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().ProjectAlerts.IgnoreQueryFilters()
            .AnyAsync(alert => alert.MonitoringId == monitoringId && alert.Kind == ProjectAlertKind.ConnectionLost, TestContext.CancellationToken);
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
