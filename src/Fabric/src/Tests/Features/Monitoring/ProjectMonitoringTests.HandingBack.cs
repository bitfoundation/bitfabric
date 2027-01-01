using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Server.Api.Infrastructure.Data;
using Bit.Fabric.Shared.Features.Monitoring;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>An approval bit Fabric no longer uses goes back to the app that gave it (bitfabric-internal/specs/monitoring.md, Disconnecting).</summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    [DataRow("disconnect")]
    [DataRow("remove")]
    [DataRow("reconnect")]
    public async Task AnApprovalNoLongerUsed_Should_GoBackToTheApp(string how)
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var projects = client.GetController<IMonitoringsController>();
        var environment = await Connect(projects, customerApp, "customer.example");
        var jobs = server.ApiApp.Services.GetRequiredService<HeldEmails>().HandBacks;
        Assert.IsEmpty(jobs, "The first approval replaces none.");

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var oauthClient = scope.ServiceProvider.GetRequiredService<MonitoringOAuthClient>();
        var refreshToken = oauthClient.Unprotect((await scope.ServiceProvider.GetRequiredService<AppDbContext>().ProjectConnections.IgnoreQueryFilters()
            .Where(connection => connection.MonitoringId == environment.Id).Select(connection => connection.ProtectedRefreshToken).SingleAsync(TestContext.CancellationToken))!);

        await (how switch
        {
            "disconnect" => projects.Disconnect(environment.Id, TestContext.CancellationToken),
            "remove" => projects.Delete(environment.Id, TestContext.CancellationToken),
            _ => Connect(projects, customerApp, "customer.example")
        });

        var job = jobs.Single();
        Assert.DoesNotContain(refreshToken, string.Join(' ', job.Args), "The token never waits in clear text.");

        // The app doesn't answer, so the job is tried again.
        customerApp.Answers = false;
        await Assert.ThrowsExactlyAsync<HttpRequestException>(HandBack);
        Assert.IsEmpty(customerApp.HandedBack);

        customerApp.Answers = true;
        await HandBack();
        Assert.AreSequenceEqual(new[] { refreshToken }, customerApp.HandedBack);

        // An app from before it had the address isn't asked.
        customerApp.NamesInstead["revocation_endpoint"] = null;
        await HandBack();
        Assert.HasCount(1, customerApp.HandedBack);

        Task HandBack() => (Task)job.Method.Invoke(oauthClient, [.. job.Args.SkipLast(1), TestContext.CancellationToken])!;
    }
}
