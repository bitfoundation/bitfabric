using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Tests.Features.Growth;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// Connecting an app, and a team disconnecting it, as business numbers (bitfabric-internal/specs/growth.md, Business
/// metrics): counted by step, kind and environment, with nothing of the app, its address or its team.
/// </summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    public async Task ConnectingAndDisconnectingAnApp_Should_BeCounted_WithNothingOfTheApp()
    {
        using var recorder = new MetricRecorder("monitoring.connects", "monitoring.disconnections");

        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var monitorings = client.GetController<IMonitoringsController>();

        var project = await Connect(monitorings, customerApp, "customer.example", environment: "Acme EU-West");

        Assert.IsTrue(recorder.Has("monitoring.connects", ("monitoring.connect.step", "started"), ("monitoring.connect.kind", "new_project"), ("monitoring.environment", "other")));
        Assert.IsTrue(recorder.Has("monitoring.connects", ("monitoring.connect.step", "approved"), ("monitoring.connect.kind", "new_project"), ("monitoring.environment", "other")));

        await monitorings.Disconnect(project.Id, TestContext.CancellationToken);

        Assert.IsTrue(recorder.Has("monitoring.disconnections", ("monitoring.disconnection.reason", "disconnected"), ("monitoring.environment", "other")));

        foreach (var tag in recorder.AllTags)
        {
            Assert.DoesNotContain("customer.example", tag);
            Assert.DoesNotContain("Customer app", tag);
            Assert.DoesNotContain("Acme", tag);
        }
    }
}
