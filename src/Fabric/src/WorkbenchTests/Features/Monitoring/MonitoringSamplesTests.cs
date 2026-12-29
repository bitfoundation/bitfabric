using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Infrastructure.Exceptions;
using Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;
using Bunit;

namespace Bit.Fabric.WorkbenchTests.Features.Monitoring;

/// <summary>The monitoring samples are in states bit Fabric's server leaves behind, and their stand-ins connect an app the way it does.</summary>
[TestClass, TestCategory("UnitTest")]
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
