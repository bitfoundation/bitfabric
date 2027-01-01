using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Server.Api.Infrastructure.Data;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>A project's page as the team goes from one of its environments to another (bitfabric-internal/specs/monitoring.md, Projects and environments).</summary>
public partial class ProjectMonitoringTests
{
    private static readonly TimeSpan pageTimeout = TimeSpan.FromSeconds(60);

    /// <summary>The team picks Staging with Production's Alerts open, removes the email there and saves.</summary>
    [TestMethod]
    public async Task SavingTheAlertsOfAnotherEnvironment_Should_ChangeItsOwnRoutes()
    {
        var staging = new FakeCustomerApp { Address = "https://staging.customer.example", Server = "https://staging.customer.example" };
        var customerApp = new FakeCustomerApp { Others = { staging } };
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var (production, test) = await ConnectTwoEnvironments(client, customerApp, staging);
        var incidents = client.GetController<IProjectIncidentsController>();

        foreach (var (environment, name) in new[] { (production, "production"), (test, "staging") })
        {
            var settings = await incidents.GetAlertSettings(environment.Id, TestContext.CancellationToken);
            settings.Routes = [.. settings.Routes, new() { Step = 0, Channel = ProjectAlertChannel.Webhook, WebhookFormat = ProjectWebhookFormat.Slack, Address = $"{FakeCustomerApp.WebhookOrigin}/{name}" }];
            await incidents.SaveAlertSettings(settings, TestContext.CancellationToken);
        }

        var productionBefore = await StoredRoutes(server, production.Id);
        var stagingBefore = await StoredRoutes(server, test.Id);
        TestContext.WriteLine($"Before Save\n  Production\n{productionBefore}\n  Staging\n{stagingBefore}");

        await using var ctx = server.CreateBunitContext();
        var cut = await RenderProjectPage(ctx, client, production, "alerts");
        cut.WaitForAssertion(() => Assert.HasCount(3, cut.FindAll(".alerts .routes li")), pageTimeout);

        Pick(cut, test);
        cut.WaitForAssertion(() => Assert.Contains("Staging", cut.Find("nav.environments [aria-current=page]").TextContent), pageTimeout);
        cut.WaitForAssertion(() => Assert.HasCount(3, cut.FindAll(".alerts .routes li")), pageTimeout);

        cut.FindAll(".alerts .routes li").Single(route => route.TextContent.Contains("email")).QuerySelector("button")!.Click();
        cut.FindAll(".alerts .actions button").First().Click();
        await WaitUntil(async () => await StoredRoutes(server, test.Id) != stagingBefore);

        var productionAfter = await StoredRoutes(server, production.Id);
        var stagingAfter = await StoredRoutes(server, test.Id);
        TestContext.WriteLine($"After Save\n  Production\n{productionAfter}\n  Staging\n{stagingAfter}");

        Assert.AreEqual(productionBefore, productionAfter);
        Assert.AreEqual(string.Join('\n', stagingBefore.Split('\n').Where(route => route.Contains("Email") is false)), stagingAfter,
            "Staging keeps its own webhook and push, without the email.");
    }

    /// <summary>Each tab that reads its environment as it opens.</summary>
    [TestMethod]
    public async Task EveryTab_Should_OpenAnew_ForAnotherEnvironment()
    {
        var staging = new FakeCustomerApp { Address = "https://staging.customer.example", Server = "https://staging.customer.example" };
        var customerApp = new FakeCustomerApp { Others = { staging } };
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var (production, test) = await ConnectTwoEnvironments(client, customerApp, staging);

        List<string> kept = [];

        foreach (var (tab, type) in new[]
        {
            ("map", typeof(ProjectMap)), ("history", typeof(ProjectHistory)), ("incidents", typeof(ProjectIncidents)), ("performance", typeof(ProjectPerformance)),
            ("scans", typeof(ProjectScans)), ("sla", typeof(ProjectSla)), ("status", typeof(ProjectStatusPage)), ("alerts", typeof(ProjectAlerts)),
            ("deployments", typeof(ProjectDeployments)), ("settings", typeof(ProjectSettings))
        })
        {
            await using var ctx = server.CreateBunitContext();
            var cut = await RenderProjectPage(ctx, client, production, tab);
            object? Shown() => cut.FindComponents<IComponent>().Select(component => component.Instance).SingleOrDefault(instance => instance.GetType() == type);

            cut.WaitForAssertion(() => Assert.IsNotNull(Shown(), tab), pageTimeout);
            var ofProduction = Shown();

            Pick(cut, test);
            cut.WaitForAssertion(() => Assert.Contains("Staging", cut.Find("nav.environments [aria-current=page]").TextContent), pageTimeout);

            if (ReferenceEquals(ofProduction, Shown()))
            {
                kept.Add(tab);
            }
        }

        Assert.IsEmpty(kept, $"Still the other environment's: {string.Join(", ", kept)}");
    }

    private async Task<(MonitoringDto Production, MonitoringDto Staging)> ConnectTwoEnvironments(AppClient client, FakeCustomerApp production, FakeCustomerApp staging)
    {
        var projects = client.GetController<IMonitoringsController>();
        var first = await Connect(projects, production, "customer.example");

        return (first, await Connect(projects, staging, "staging.customer.example", first.ProjectId, "Staging"));
    }

    /// <summary>The project's page as the team's member sees it: the app's own clients of the api read the tokens its storage keeps.</summary>
    private static async Task<IRenderedComponent<CascadingAuthenticationState>> RenderProjectPage(BunitContext ctx, AppClient client, MonitoringDto environment, string tab)
    {
        var storage = ctx.Services.GetRequiredService<IStorageService>();

        foreach (var key in new[] { "access_token", "refresh_token" })
        {
            await storage.SetItem(key, await client.Services.GetRequiredService<IStorageService>().GetItem(key));
        }

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.ProjectEnvironment(environment.ProjectId, environment.Id)}?tab={tab}");

        return ctx.Render<CascadingAuthenticationState>(parameters => parameters
            .AddChildContent<ProjectPage>(page => page.Add(p => p.ProjectId, environment.ProjectId).Add(p => p.MonitoringId, environment.Id)));
    }

    /// <summary>What the router does as an environment's pill is pressed: the same page, with the other environment's id.</summary>
    private static void Pick(IRenderedComponent<CascadingAuthenticationState> cut, MonitoringDto environment)
        => cut.Render(parameters => parameters
            .AddChildContent<ProjectPage>(page => page.Add(p => p.ProjectId, environment.ProjectId).Add(p => p.MonitoringId, environment.Id)));

    /// <summary>An environment's alert routes as the database holds them, one on each line.</summary>
    private async Task<string> StoredRoutes(AppTestServer server, Guid monitoringId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var routes = await scope.ServiceProvider.GetRequiredService<AppDbContext>().ProjectAlertRoutes.IgnoreQueryFilters().AsNoTracking()
            .Where(route => route.MonitoringId == monitoringId)
            .OrderBy(route => route.Step).ThenBy(route => route.Channel)
            .ToListAsync(TestContext.CancellationToken);

        return string.Join('\n', routes.Select(route => $"    step {route.Step}, after {route.DelayMinutes} min, {route.Channel}{(route.Address is null ? null : $" {route.Address}")}, id {route.Id}"));
    }

    private async Task WaitUntil(Func<Task<bool>> isTrue)
    {
        for (var attempt = 0; attempt < 120 && await isTrue() is false; attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500), TestContext.CancellationToken);
        }
    }
}
