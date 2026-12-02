using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bunit;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// What the approved designs showed and the pages lacked, rendered in memory: the last step of adding a
/// project, with each location's first check as it arrives and the next steps, and the project card's 30 days. What the
/// api returns is ProjectMonitoringTests.Leftovers's to check; this checks what the pages make of it.
/// </summary>
[TestClass, TestCategory("UITest")]
public class ProjectConnectedTests
{
    [TestMethod]
    public async Task TheLastStep_Should_ShowEachLocationsFirstCheck_AsItArrives_AndLeadToTheNextSteps()
    {
        var monitoringId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        ProjectNetworkReadingDto eastern = new() { Location = "enam", Colo = "IAD", At = now, ResponseMs = 96 };
        ProjectNetworkReadingDto oceania = new() { Location = "oc", Colo = "SYD", At = now, ResponseMs = 131 };

        MonitoringDetailsDto Details(params ProjectNetworkReadingDto[] readings) => new()
        {
            Monitoring = new() { Id = monitoringId, ProjectId = monitoringId, Name = "Customer app", Address = "https://customer.example", Locations = ["enam", "oc"], ConnectionStatus = ProjectConnectionStatus.Connected, Health = ProjectHealth.Operational },
            Checks =
            [
                new() { Key = "AppDbContext", Title = "Database", Category = "Platform", IconName = "Database", Status = HealthCheckStatus.Healthy },
                new() { Key = "googleSignIn", Title = "Sign in with Google", Category = "Identity", Status = HealthCheckStatus.Degraded, IsNotConfigured = true }
            ],
            CheckedAt = now,
            HomePageMs = 212,
            NetworkReadings = readings
        };

        // Germany read the report the moment the approval came back; Eastern North America has answered, Oceania not yet.
        var current = Details(eastern);
        var controller = A.Fake<IMonitoringsController>();
        A.CallTo(() => controller.GetMonitoring(monitoringId, A<CancellationToken>._)).ReturnsLazily(() => current);

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(controller))).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = ctx.Render<ProjectConnected>(parameters => parameters.Add(p => p.MonitoringId, monitoringId));

        cut.WaitForAssertion(() => Assert.Contains("Customer app is connected", cut.Markup));

        var markup = cut.Markup;
        Assert.Contains("The first checks are running from every location", markup);
        Assert.Contains("Germany", markup);
        Assert.Contains("212 ms", markup, "Germany's home page, timed in the round that read the report.");
        Assert.Contains("Eastern North America", markup);
        Assert.Contains("96 ms, data center IAD", markup, "Every reading names the data center it ran in.");
        Assert.Contains("Oceania", markup);
        Assert.Contains("checking…", markup, "Oceania hasn't answered yet.");
        Assert.Contains("2 parts of your app found", markup);
        Assert.Contains("Not configured", markup);

        // The three next steps, each leading to where it is done.
        Assert.Contains("Alerts on this device", markup);
        Assert.Contains("Turn on", markup);
        Assert.Contains($"href=\"/projects/{monitoringId}/{monitoringId}?tab=alerts\"", markup, "The environment's page, in its project (an environment's own project has its id).");
        Assert.Contains("Your status page", markup);
        Assert.Contains($"href=\"/projects/{monitoringId}/{monitoringId}?tab=status\"", markup);
        Assert.Contains("Your team", markup);
        Assert.Contains($"href=\"{PageUrls.ManageMyTenants}\"", markup);
        Assert.Contains($"href=\"/projects/{monitoringId}/{monitoringId}\"", markup, "Open the project.");

        // Oceania's first reading comes in a minute later: the page looks again on its own.
        current = Details(eastern, oceania);

        cut.WaitForAssertion(() => Assert.Contains("Every location has answered.", cut.Markup), TimeSpan.FromSeconds(20));
        Assert.Contains("131 ms, data center SYD", cut.Markup);
        Assert.DoesNotContain("checking…", cut.Markup);
    }

    /// <summary>
    /// An app added on another project's page whose bit.json names a different project is in that one after its first round
    /// (See ProjectLinker), and the last step says so rather than leaving it to be found (bitfoundation/bitfabric#267).
    /// </summary>
    [TestMethod]
    public async Task TheLastStep_Should_SayTheAppIsInAnotherProject_ThanTheOneItWasAddedTo()
    {
        var monitoringId = Guid.NewGuid();
        var addedTo = Guid.NewGuid();
        var controller = A.Fake<IMonitoringsController>();
        A.CallTo(() => controller.GetMonitoring(monitoringId, A<CancellationToken>._)).Returns(new MonitoringDetailsDto
        {
            Monitoring = new() { Id = monitoringId, ProjectId = monitoringId, Name = "Todo", ProjectName = "Todo", Address = "https://todo.customer.example", ConnectionStatus = ProjectConnectionStatus.Connected, Health = ProjectHealth.Operational }
        });

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(controller))).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = ctx.Render<ProjectConnected>(parameters => parameters.Add(p => p.MonitoringId, monitoringId).Add(p => p.AddedTo, addedTo));
        cut.WaitForAssertion(() => Assert.Contains("Todo is connected", cut.Markup));
        Assert.Contains("bit.json names a different project from the one you added it to, so it is in Todo.", cut.Markup);

        var inItsProject = ctx.Render<ProjectConnected>(parameters => parameters.Add(p => p.MonitoringId, monitoringId).Add(p => p.AddedTo, monitoringId));
        inItsProject.WaitForAssertion(() => Assert.Contains("Todo is connected", inItsProject.Markup));
        Assert.DoesNotContain("names a different project", inItsProject.Markup, "It is in the project it was added to.");
    }

    [TestMethod]
    public async Task TheProjectCard_Should_DrawItsLast30Days_ABarADay_ThatOpenTheHistory()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var monitoringId = Guid.NewGuid();

        MonitoringDto project = new()
        {
            Id = monitoringId,
            Name = "Customer app",
            Address = "https://customer.example",
            ConnectionStatus = ProjectConnectionStatus.Connected,
            Health = ProjectHealth.Operational,
            Uptime30Days = 99.5,
            Last30Days = [.. Enumerable.Range(0, 30).Select(index => new ProjectDayDto
            {
                Date = today.AddDays(index - 29),
                Tone = index switch { < 10 => ProjectDayTone.NoData, 20 => ProjectDayTone.Down, 25 => ProjectDayTone.Degraded, _ => ProjectDayTone.Ok },
                DownMinutes = index is 20 ? 12 : 0,
                DegradedMinutes = index is 25 ? 5 : 0
            })]
        };

        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = ctx.Render<ProjectCard>(parameters => parameters.Add(p => p.Project, project));

        var bars = cut.FindAll(".day-bars .bar");
        Assert.HasCount(30, bars, "A bar a day.");
        Assert.HasCount(10, bars.Where(bar => bar.ClassList.Contains("tone-nodata")), "The days before it was watched.");
        Assert.Contains("tone-down", bars[20].ClassName!);
        Assert.Contains("tone-degraded", bars[25].ClassName!);
        Assert.Contains("12 min down", bars[20].GetAttribute("title")!, "Each bar's tooltip says how its day went.");

        Assert.AreEqual($"/projects/{project.ProjectId}/{monitoringId}?tab=history", cut.Find(".day-bars").GetAttribute("href"));
        Assert.Contains("30 days", cut.Markup);
        Assert.Contains("Uptime 99.50%", cut.Markup);
    }

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;
}
