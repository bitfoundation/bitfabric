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
        await Page.GetByRole(AriaRole.Combobox, new() { Name = "Select language" }).ClickAsync();
        await Page.GetByRole(AriaRole.Option, new() { Name = "فارسی" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Uri(server.WebAppAddress, $"fa-IR/status/{slug}").ToString());
        await Expect(Page.Locator("html")).ToHaveAttributeAsync("dir", "rtl");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "All systems operational" })).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AVisitor_Should_FollowThePage_AndStop()
    {
        await using var server = await StartPrerenderingServer();

        var slug = await PublishAStatusPage(server);
        var auth = Guid.NewGuid().ToString("N");

        // The browser's side of a push subscription, which otherwise needs the browser vendor's push service.
        await Page.AddInitScriptAsync($$"""
            Object.defineProperty(Notification, 'permission', { get: () => 'granted' });
            Notification.requestPermission = async () => 'granted';
            const subscription = { toJSON: () => ({ endpoint: 'https://fcm.googleapis.com/fcm/send/{{auth}}', keys: { p256dh: 'p256dh', auth: '{{auth}}' } }) };
            const registration = { active: { state: 'activated' }, pushManager: { getSubscription: async () => subscription, subscribe: async () => subscription } };
            ServiceWorkerContainer.prototype.getRegistration = async () => registration;
            """);

        await Page.GotoAsync(new Uri(server.WebAppAddress, $"en-US/status/{slug}").ToString());
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Get notified" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Stop following" })).ToBeVisibleAsync();
        Assert.AreEqual(1, await CountFollowers(server, slug, auth));

        await Page.ReloadAsync();
        await Page.WaitForBlazorInteractive();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Stop following" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Get notified" })).ToBeEnabledAsync();
        Assert.AreEqual(0, await CountFollowers(server, slug, auth));
    }

    [TestMethod]
    [DataRow(nameof(BlazorWebAppMode.BlazorServer))]
    [DataRow(nameof(BlazorWebAppMode.BlazorWebAssembly))]
    public async Task ATeamsOwnHostName_Should_ShowThePageInteractive_WithNothingNamingBitFabric(string blazorMode)
    {
        await using var server = await StartPrerenderingServer(blazorMode);

        // Browsers send every name under localhost to this machine.
        var hostname = $"status-{Guid.NewGuid():N}.localhost";
        var slug = await PublishAStatusPage(server, hostname);

        await Page.GotoAsync(new UriBuilder(server.WebAppAddress) { Host = hostname }.ToString());
        await Page.WaitForBlazorInteractive();

        await Expect(Page).ToHaveURLAsync(new Regex($"/en-US/status/{slug}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "All systems operational" })).ToBeVisibleAsync();
        await Expect(Page.Locator("body")).Not.ToContainTextAsync("bit Fabric");
        await Expect(Page).Not.ToHaveTitleAsync(new Regex("bit Fabric"));
    }

    [TestMethod]
    public async Task AnAddressWithNoStatusPage_Should_ShowTheNotFoundPage()
    {
        await using var server = await StartPrerenderingServer();

        await Page.GotoAsync(new Uri(server.WebAppAddress, "en-US/status/no-such-page").ToString());

        await Expect(Page.GetByText("There is nothing here.")).ToBeVisibleAsync();
    }

    private async Task<int> CountFollowers(AppTestServer server, string slug, string auth)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().StatusPageFollowers.IgnoreQueryFilters()
            .CountAsync(follower => follower.StatusPage!.Slug == slug && follower.PushNotificationSubscription!.Auth == auth, TestContext.CancellationToken);
    }

    /// <summary>Prerendering as deployed, which Development, the tests' environment, turns off.</summary>
    private async Task<AppTestServer> StartPrerenderingServer(string blazorMode = nameof(BlazorWebAppMode.BlazorServer))
    {
        var server = new AppTestServer(Context);
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = blazorMode;
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);
        return server;
    }

    /// <summary>A watched project with its page published, as the add flow and the Status page tab leave it.</summary>
    private async Task<string> PublishAStatusPage(AppTestServer server, string? hostname = null)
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
            CustomHostname = hostname,
            CustomHostnameState = hostname is null ? null : "active",
            CustomHostnameVerifiedOn = hostname is null ? null : now,
            Languages = ["en-US"],
            Components = [new() { Id = Guid.CreateVersion7(), TenantId = tenant.Id, Name = [new() { Culture = "en-US", Text = "Website and app" }], CheckKeys = ["AppDbContext"] }]
        };

        await dbContext.AddRangeAsync(tenant, parent, project, page);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return slug;
    }
}
