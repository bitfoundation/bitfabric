using Bit.BlazorUI;
using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bunit;
using Microsoft.Extensions.Time.Testing;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// The last step of adding a project, rendered in memory: each location's first check as it arrives, the next steps, and
/// the project the app is in.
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

        cut.WaitForAssertion(() => Assert.Contains("The first checks from every location are in.", cut.Markup), TimeSpan.FromSeconds(20));
        Assert.Contains("131 ms, data center SYD", cut.Markup);
        Assert.DoesNotContain("checking…", cut.Markup);
    }

    /// <summary>A location whose check got no answer has its reading too, so what stands above the locations says only that they are all in.</summary>
    [TestMethod]
    public async Task ALocationWithoutAnAnswer_Should_NotBeSaidToHaveAnswered()
    {
        var monitoringId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        var controller = A.Fake<IMonitoringsController>();
        A.CallTo(() => controller.GetMonitoring(monitoringId, A<CancellationToken>._)).Returns(new MonitoringDetailsDto
        {
            Monitoring = new() { Id = monitoringId, ProjectId = monitoringId, Name = "Customer app", Address = "https://customer.example", Locations = ["enam", "oc"], ConnectionStatus = ProjectConnectionStatus.Connected, Health = ProjectHealth.Operational },
            CheckedAt = now,
            HomePageMs = 212,
            NetworkReadings = [new() { Location = "enam", Colo = "IAD", At = now, ResponseMs = 96 }, new() { Location = "oc", Colo = "SYD", At = now }]
        });

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(controller))).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = ctx.Render<ProjectConnected>(parameters => parameters.Add(p => p.MonitoringId, monitoringId));

        cut.WaitForAssertion(() => Assert.Contains("no answer, data center SYD", cut.Markup));
        Assert.Contains("The first checks from every location are in.", cut.Markup);
        Assert.DoesNotContain("has answered", cut.Markup);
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

    /// <summary>
    /// The page looks for three minutes. One look that fails, such as a phone without a connection for a moment, isn't the
    /// last, and once it stopped looking nothing on it turns any more.
    /// </summary>
    [TestMethod]
    public async Task TheLastStep_Should_GoOnAfterAFailedLook_AndSayWhenItStoppedLooking()
    {
        var monitoringId = Guid.NewGuid();
        var time = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var looks = 0;
        ProjectNetworkReadingDto eastern = new() { Location = "enam", Colo = "IAD", At = time.GetUtcNow(), ResponseMs = 96 };

        var controller = A.Fake<IMonitoringsController>();
        A.CallTo(() => controller.GetMonitoring(monitoringId, A<CancellationToken>._)).ReturnsLazily(() => ++looks is 2
            ? throw new TransientException("Can't reach the server.")
            : new MonitoringDetailsDto
            {
                Monitoring = new() { Id = monitoringId, ProjectId = monitoringId, Name = "Customer app", Address = "https://customer.example", Locations = ["enam", "oc"], ConnectionStatus = ProjectConnectionStatus.Connected, Health = ProjectHealth.Operational },
                CheckedAt = time.GetUtcNow(),
                HomePageMs = 212,
                NetworkReadings = looks > 2 ? [eastern] : []
            });

        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext(services =>
        {
            services.AddScoped(_ => controller);
            services.AddSingleton<TimeProvider>(time);
        });

        var cut = ctx.Render<ProjectConnected>(parameters => parameters.Add(p => p.MonitoringId, monitoringId));
        cut.WaitForAssertion(() => Assert.HasCount(2, cut.FindComponents<BitRingLoading>()));

        async Task Pass(TimeSpan span)
        {
            for (var end = time.GetUtcNow() + span; time.GetUtcNow() < end;)
            {
                time.Advance(TimeSpan.FromSeconds(5));
                await Task.Delay(50, TestContext.CancellationToken);
            }
        }

        // The second look fails, the third has Eastern North America's answer.
        await Pass(TimeSpan.FromSeconds(15));
        cut.WaitForAssertion(() => Assert.Contains("96 ms, data center IAD", cut.Markup), TimeSpan.FromSeconds(20));
        Assert.HasCount(1, cut.FindComponents<BitRingLoading>(), "Oceania is still looked for.");

        await Pass(TimeSpan.FromMinutes(3));
        cut.WaitForAssertion(() => Assert.IsEmpty(cut.FindComponents<BitRingLoading>(), "It stopped looking for Oceania."));
        Assert.Contains("Not checked yet", cut.Markup);
        Assert.DoesNotContain("The first checks are running", cut.Markup);
    }

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;
}
