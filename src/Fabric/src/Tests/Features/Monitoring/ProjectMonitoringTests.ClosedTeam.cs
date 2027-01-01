using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Server.Api.Infrastructure.Data;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>What closing a team does to its projects (bitfabric-internal/specs/teams.md, Closing a team).</summary>
public partial class ProjectMonitoringTests
{
    /// <summary>
    /// From the moment a team is closed, its projects aren't checked and its status page answers on no address. Its deletion
    /// hands the approvals back to the apps and takes the page's host name from Cloudflare.
    /// </summary>
    [TestMethod]
    public async Task AClosedTeamsProjects_Should_NotBeWatched_AndBeDisconnectedWhenItIsDeleted()
    {
        var customerApp = new FakeCustomerApp();
        var cloudflare = new FakeCloudflare();
        await using var server = await StartServer(customerApp, cloudflare: cloudflare);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var environment = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var page = await statusPages.GetStatusPage(environment.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);
        var hostname = $"status-{Guid.NewGuid():N}.customer.example";
        page = await statusPages.ConnectCustomHostname(new() { MonitoringId = environment.Id, Hostname = hostname }, TestContext.CancellationToken);
        cloudflare.Publish(StatusPageSettingsDto.VerificationRecordOf(hostname), page.CustomHostnameVerificationToken!);
        await statusPages.RefreshCustomHostname(environment.Id, TestContext.CancellationToken);
        await statusPages.RefreshCustomHostname(environment.Id, TestContext.CancellationToken);

        await using var visitor = server.CreateAppClient();
        var publicStatus = visitor.GetController<IPublicStatusController>();
        await publicStatus.Get(page.Slug!, "en-US", TestContext.CancellationToken);
        Assert.AreEqual(page.Slug, await publicStatus.SlugOf(hostname, TestContext.CancellationToken));

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var closing = scope.ServiceProvider.GetRequiredService<TenantClosing>();
        var watched = dbContext.Monitorings.IgnoreQueryFilters().Watched().Where(project => project.Id == environment.Id);
        Assert.IsTrue(await watched.AnyAsync(TestContext.CancellationToken));
        var team = await dbContext.Tenants.SingleAsync(tenant => dbContext.Monitorings.IgnoreQueryFilters().Any(project => project.Id == environment.Id && project.TenantId == tenant.Id), TestContext.CancellationToken);

        await closing.Close(team, (Guid.Empty, Guid.Empty), TimeSpan.FromDays(30), new("https://bitfabric.test"), TestContext.CancellationToken);

        Assert.IsFalse(await watched.AnyAsync(TestContext.CancellationToken), "A closed team's project is still checked.");
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => publicStatus.Get(page.Slug!, "en-US", TestContext.CancellationToken));
        Assert.IsTrue(string.IsNullOrEmpty(await publicStatus.SlugOf(hostname, TestContext.CancellationToken)));
        Assert.IsEmpty(server.ApiApp.Services.GetRequiredService<HeldEmails>().HandBacks, "Opened again, it goes on with the approvals it has.");

        await closing.Delete(team, TestContext.CancellationToken);

        Assert.HasCount(1, server.ApiApp.Services.GetRequiredService<HeldEmails>().HandBacks);
        Assert.AreSequenceEqual(new[] { $"ch-{hostname}" }, cloudflare.Deleted.ToArray());
        Assert.IsFalse(await dbContext.StatusPages.IgnoreQueryFilters().AnyAsync(statusPage => statusPage.Slug == page.Slug, TestContext.CancellationToken));
    }
}
