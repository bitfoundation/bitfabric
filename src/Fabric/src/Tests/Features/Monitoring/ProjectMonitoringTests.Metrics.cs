using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Tests.Features.Growth;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// Connecting an app, and a team disconnecting it, as business numbers (bitfabric-internal/specs/growth.md, Business
/// metrics): counted by step, kind and environment, once each, with nothing of the app, its address or its team.
/// </summary>
public partial class ProjectMonitoringTests
{
    [TestMethod, DoNotParallelize]
    public async Task ConnectingAndDisconnectingAnApp_Should_BeCounted_WithNothingOfTheApp()
    {
        using var recorder = new MetricRecorder("monitoring.connects", "monitoring.disconnections");

        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var monitorings = client.GetController<IMonitoringsController>();

        var project = await Connect(monitorings, customerApp, "customer.example", environment: "Acme EU-West");

        Assert.AreEqual(2, recorder.Count("monitoring.connects"), "Started and approved.");
        Assert.AreEqual(1, recorder.Count("monitoring.connects", ("monitoring.connect.step", "started"), ("monitoring.connect.kind", "new_project"), ("monitoring.environment", "other")));
        Assert.AreEqual(1, recorder.Count("monitoring.connects", ("monitoring.connect.step", "approved"), ("monitoring.connect.kind", "new_project"), ("monitoring.environment", "other")));

        await monitorings.Disconnect(project.Id, TestContext.CancellationToken);

        // The client retries a request whose answer it didn't get, after the first went through: it changes nothing.
        var again = await monitorings.Disconnect(project.Id, TestContext.CancellationToken);

        Assert.AreEqual(ProjectConnectionStatus.Disconnected, again.ConnectionStatus);
        Assert.AreEqual(1, recorder.Count("monitoring.disconnections"), "One disconnection, however many times it's asked for.");
        Assert.AreEqual(1, recorder.Count("monitoring.disconnections", ("monitoring.disconnection.reason", "disconnected"), ("monitoring.environment", "other")));

        foreach (var tag in recorder.AllTags)
        {
            Assert.DoesNotContain("customer.example", tag);
            Assert.DoesNotContain("Customer app", tag);
            Assert.DoesNotContain("Acme", tag);
        }
    }
}
