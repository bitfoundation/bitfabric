using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Tenants;
using Bit.Fabric.Server.Api.Infrastructure.Data;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// A project's public status page as a visitor meets it (bitfabric-internal/specs/monitoring.md, Status page): the banner,
/// the parts of the app and their 90 days, without anything of bit Fabric's own around them.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class StatusPageUITests : AppPageTest
{
    [TestMethod]
    public async Task AVisitor_Should_SeeHowTheAppIsDoing_WithoutBitFabricAroundIt()
    {
        await using var server = await StartPrerenderingServer();

        var slug = await PublishAStatusPage(server);

        await Page.GotoAsync(new Uri(server.WebAppAddress, $"en-US/status/{slug}").ToString());
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "All systems operational" })).ToBeVisibleAsync();
        await Expect(Page.GetByText("Website and app")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Get notified" })).ToBeVisibleAsync();

        // The team's brand, and who watches the page, which its own host name leaves out (See ProjectMonitoringTests.WhiteLabel).
        await Expect(Page.Locator(".status-site")).ToHaveAttributeAsync("style", new Regex("--bit-clr-pri:#0f766e"));
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "bit Fabric" })).ToHaveAttributeAsync("href", "https://bitfabric.co");

        await Expect(Page.Locator("header.top-bar")).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Projects" })).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Main)).ToHaveCountAsync(1);

        // Another language loads the page anew, right to left in Persian.
        await Page.Locator(".languages summary").ClickAsync();
        await Page.Locator(".languages a[hreflang=fa-IR]").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Uri(server.WebAppAddress, $"fa-IR/status/{slug}").ToString());
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "All systems operational" })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AVisitorWhoFollowsThePage_Should_StillSeeItFollowed_OnceThePageIsInteractive()
    {
        await using var server = await StartPrerenderingServer();

        var slug = await PublishAStatusPage(server);

        // What following leaves in the browser, whose real push subscription needs the browser vendor's push service.
        await Page.AddInitScriptAsync($$"""
            localStorage.setItem('bit-status-following:{{slug}}', '1');
            PushManager.prototype.getSubscription = async () => ({});
            Object.defineProperty(Notification, 'permission', { get: () => 'granted' });
            ServiceWorkerContainer.prototype.getRegistration = async () => ({ pushManager: Object.create(PushManager.prototype) });
            """);

        await Page.GotoAsync(new Uri(server.WebAppAddress, $"en-US/status/{slug}").ToString());
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Stop following" })).ToBeVisibleAsync();
        await Expect(Page.Locator("[data-follow]")).ToBeDisabledAsync();
    }

    [TestMethod]
    public async Task AnAddressWithNoStatusPage_Should_ShowTheNotFoundPage()
    {
        await using var server = await StartPrerenderingServer();

        await Page.GotoAsync(new Uri(server.WebAppAddress, "en-US/status/no-such-page").ToString());

        await Expect(Page.GetByText("There is nothing here.")).ToBeVisibleAsync();
    }

    /// <summary>Prerendering as deployed, which Development, the tests' environment, turns off.</summary>
    private async Task<AppTestServer> StartPrerenderingServer()
    {
        var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true")
                    .Start(TestContext.CancellationToken);
        return server;
    }

    /// <summary>A watched project with its page published, as the add flow and the Status page tab leave it.</summary>
    private async Task<string> PublishAStatusPage(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var slug = $"ui-{Guid.NewGuid():N}"[..20];

        Tenant tenant = new() { Id = Guid.CreateVersion7(), Name = slug, Title = "Test team", AccentColor = "#0f766e" };
        Bit.Fabric.Server.Api.Features.Projects.Models.Project parent = new() { Id = Guid.CreateVersion7(), TenantId = tenant.Id, Name = "Customer app", CreatedOn = now.AddDays(-3) };
        ProjectMonitoring project = new()
        {
            Id = Guid.CreateVersion7(),
            TenantId = tenant.Id,
            ProjectId = parent.Id,
            Environment = ProjectMonitoring.Production,
            Address = "https://customer.example",
            ServerAddress = "https://customer.example",
            Name = "Customer app",
            CreatedOn = now.AddDays(-3),
            LastCheckedAt = now,
            Health = ProjectHealth.Operational,
            ConnectionStatus = ProjectConnectionStatus.Connected
        };
        Bit.Fabric.Server.Api.Features.Monitoring.Models.StatusPage page = new()
        {
            Id = Guid.CreateVersion7(),
            MonitoringId = project.Id,
            TenantId = tenant.Id,
            Slug = slug,
            IsPublished = true,
            Languages = ["en-US"],
            Components = [new() { Id = Guid.CreateVersion7(), TenantId = tenant.Id, Name = [new() { Culture = "en-US", Text = "Website and app" }], CheckKeys = ["AppDbContext"] }]
        };

        await dbContext.AddRangeAsync(tenant, parent, project, page);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return slug;
    }
}
