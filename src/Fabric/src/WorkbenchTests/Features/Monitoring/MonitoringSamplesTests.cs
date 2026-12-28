using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects;
using Bit.Fabric.Shared.Infrastructure.Exceptions;
using Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;
using Bunit;

namespace Bit.Fabric.WorkbenchTests.Features.Monitoring;

/// <summary>The monitoring samples are in states bit Fabric's server leaves behind, and their stand-ins connect an app the way it does.</summary>
[TestClass]
public class MonitoringSamplesTests
{
    private BunitContext ctx = default!;

    private MonitoringSampleWorld World => ctx.Services.GetRequiredService<MonitoringSampleWorld>();

    private IMonitoringsController Monitorings => ctx.Services.GetRequiredService<IMonitoringsController>();

    private IProjectIncidentsController Incidents => ctx.Services.GetRequiredService<IProjectIncidentsController>();

    [TestInitialize]
    public void Setup() => ctx = WorkbenchBunit.Create();

    [TestCleanup]
    public ValueTask Cleanup() => ctx.DisposeAsync();

    /// <summary>The first round runs before the page gets the project back, and a report it read makes the project connected.</summary>
    [TestMethod]
    public async Task AJustConnectedApp_Should_BeConnectedAndHealthy_WhileItsLocationsStillAnswer()
    {
        foreach (var id in new[] { World.Find("parcelpoint")!.Id, (await Connect(new() { Address = "taskbloom.app", Name = "Taskbloom" })).Id })
        {
            var details = await Details(id);

            Assert.AreEqual(ProjectConnectionStatus.Connected, details.Monitoring!.ConnectionStatus, details.Monitoring.Name);
            Assert.AreEqual(ProjectHealth.Operational, details.Monitoring.Health, details.Monitoring.Name);
            Assert.IsNotNull(details.CheckedAt, details.Monitoring.Name);
            Assert.IsLessThan(details.Monitoring.Locations.Length, details.NetworkReadings.Length, details.Monitoring.Name);
        }
    }

    /// <summary>As long as only the app's public /health answers, the project keeps waiting for its first report.</summary>
    [TestMethod]
    public async Task AnAppWhoseReportWasNotReadYet_Should_BeCheckedWithoutAReport()
    {
        var sample = World.Find("parcelpoint-test");
        Assert.IsNotNull(sample, "No sample waits for its first report.");

        var details = await Details(sample.Id);

        Assert.AreEqual(ProjectConnectionStatus.FirstChecks, details.Monitoring!.ConnectionStatus);
        Assert.AreEqual(ProjectHealth.Operational, details.Monitoring.Health);
        Assert.IsNotNull(details.Monitoring.LastCheckedAt);
        Assert.IsNull(details.CheckedAt);
        Assert.IsEmpty(details.Checks);
        Assert.IsNull(details.ApplicationVersion);
        Assert.IsNull(details.HomePageMs);
    }

    [TestMethod]
    [DataRow("crewboard")]
    [DataRow("brightcart-test")]
    public async Task AProjectThatNeedsReconnecting_Should_BeCheckedNow_AndKeepItsLastReportsTime(string key)
    {
        var details = await Details(World.Find(key)!.Id);

        Assert.IsGreaterThan(DateTimeOffset.UtcNow.AddMinutes(-2), details.Monitoring!.LastCheckedAt!.Value, "It is checked every minute.");
        Assert.IsLessThan(DateTimeOffset.UtcNow.AddHours(-1), details.CheckedAt!.Value, "Its report isn't read since the approval ended.");
    }

    [TestMethod]
    public async Task TheReasonAnAppGives_Should_StandInItsOwnWordsInEveryLanguage()
    {
        var culture = CultureInfo.CurrentUICulture;

        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("fa-IR");

            var reason = (await Details(World.Find("brightcart-test")!.Id)).Monitoring!.ConnectionProblem!;

            Assert.Contains("The user's security changed since the approval, such as a new password.", reason);
            Assert.StartsWith("اپ شما", reason);
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }
    }

    [TestMethod]
    public async Task Settings_Should_HaveTheEnvironment_AndSaveIt()
    {
        var test = World.Find("brightcart-test")!;
        var settings = await Incidents.GetSettings(test.Id, TestContext.CancellationToken);

        Assert.AreEqual("Test", settings.Environment);
        Assert.AreEqual(World.Find("brightcart")!.Id, settings.ProjectId);

        settings.Environment = "staging";
        var taken = await Assert.ThrowsExactlyAsync<BadRequestException>(() => Incidents.SaveSettings(settings, TestContext.CancellationToken));
        Assert.AreEqual(Taken("staging"), taken.Message);

        settings.Environment = "Preview";
        Assert.AreEqual("Preview", (await Incidents.SaveSettings(settings, TestContext.CancellationToken)).Environment);
        Assert.AreEqual("Preview", (await Details(test.Id)).Monitoring!.Environment);
    }

    [TestMethod]
    public async Task AnEnvironmentAdded_Should_JoinItsProject()
    {
        var inkpad = World.Find("inkpad")!;

        var added = await Connect(new() { Address = "test.inkpad.so", ProjectId = inkpad.Id, Environment = "Test" });

        Assert.AreEqual(inkpad.Id, added.ProjectId);
        Assert.AreEqual("Inkpad", added.Name);
        Assert.AreEqual("Test", added.Environment);

        var project = await ctx.Services.GetRequiredService<IProjectsController>().GetProject(inkpad.Id, null, TestContext.CancellationToken);
        Assert.AreSequenceEqual(["Production", "Test"], project.Monitorings.Select(environment => environment.Environment!).ToArray());
    }

    [TestMethod]
    public async Task AnEnvironmentAdded_Should_BeRefusedAsTheServerRefusesIt()
    {
        StartConnectRequestDto request = new() { Address = "test.inkpad.so", ProjectId = World.Find("inkpad")!.Id, Environment = "production" };

        var taken = await Assert.ThrowsExactlyAsync<BadRequestException>(() => Monitorings.StartConnect(request, TestContext.CancellationToken));
        Assert.AreEqual(Taken("production"), taken.Message);

        request.ProjectId = Guid.NewGuid();
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => Monitorings.StartConnect(request, TestContext.CancellationToken));
    }

    private static string Taken(string environment) => string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringEnvironmentTaken, environment);

    private Task<MonitoringDetailsDto> Details(Guid id) => Monitorings.GetMonitoring(id, TestContext.CancellationToken);

    /// <summary>The approval of an address, given and come back.</summary>
    private async Task<MonitoringDto> Connect(StartConnectRequestDto request)
    {
        var start = await Monitorings.StartConnect(request, TestContext.CancellationToken);

        return await Monitorings.CompleteConnect(new() { State = World.ApprovalStateOf(start.AuthorizeUrl!), Code = "code" }, TestContext.CancellationToken);
    }

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;
}
