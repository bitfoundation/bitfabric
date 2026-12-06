using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Client.Core.Components.Pages.Status;
using Bit.Fabric.Client.Core.Infrastructure.Services;
using Bit.Fabric.Client.Samples.Monitoring;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects;
using Bit.Fabric.Shared.Features.Projects.Dtos;
using Bunit;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// The sample project a visitor sees (bitfabric-internal/specs/monitoring.md, Its menu item shows to everyone, and a visitor
/// sees a sample project), rendered in memory: the controllers the pages inject serve it while nobody is signed in or its
/// page is open, and the api otherwise.
/// </summary>
[TestClass, TestCategory("UITest")]
public class VisitorSampleTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    private static readonly ClaimsPrincipal visitor = new(new ClaimsIdentity());

    private static ClaimsPrincipal InATeam() => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ada"), new Claim(AppClaimTypes.TENANT_ID, Guid.NewGuid().ToString())], "Test"));

    [TestMethod]
    public async Task AVisitor_Should_SeeTheSampleProject_UnderAnInvitation_WithoutTheTabsOrAddAProject()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = Render<ProjectsPage>(ctx, visitor);

        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll(".project-card")), TimeSpan.FromSeconds(30));
        var card = cut.Find(".project-card");
        Assert.Contains("Your project", card.TextContent);
        Assert.IsNotNull(card.QuerySelector($"a[href^='{PageUrls.Projects}/{MonitoringSample.ProjectId}/']"), "It opens the sample's own page.");
        Assert.Contains("Test", card.TextContent, "Its Test environment beside its Production.");

        Assert.Contains("This is a sample of what you get", cut.Find(".invitation").TextContent);
        Assert.Contains("return-url=%2Fprojects", cut.Find(".invitation a").GetAttribute("href") ?? string.Empty);
        Assert.IsEmpty(cut.FindAll(".tabs"), "The invitation takes the tabs' place.");
        Assert.DoesNotContain(link => link.GetAttribute("href")?.StartsWith(PageUrls.AddProject) is true, cut.FindAll("a"), "A visitor adds no project.");
    }

    [TestMethod]
    public async Task ATeamWithNoProjectYet_Should_SeeTheSampleUnderAddYourFirstApp()
    {
        var projects = A.Fake<IProjectsController>();
        A.CallTo(() => projects.GetProjects(A<string?>._, A<CancellationToken>._)).Returns([]);

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(projects))).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = Render<ProjectsPage>(ctx, InATeam());

        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll(".sample .project-card")), TimeSpan.FromSeconds(30));
        Assert.Contains("Add your first app", cut.Find(".empty").TextContent);
        Assert.Contains(link => link.GetAttribute("href") == PageUrls.AddProject, cut.FindAll(".empty a"), "Adding their own app comes first.");
        Assert.Contains("Your project", cut.Find(".sample .project-card").TextContent);
        A.CallTo(() => projects.GetProjects(A<string?>._, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    [TestMethod]
    public async Task AVisitor_Should_OpenTheSamplesPage_WithoutAddAnEnvironment()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var cut = Render<ProjectPage>(ctx, visitor, page => page.Add(p => p.ProjectId, MonitoringSample.ProjectId));

        cut.WaitForAssertion(() => Assert.HasCount(2, cut.FindAll("nav.environments .environment")), TimeSpan.FromSeconds(30));
        cut.WaitForAssertion(() => Assert.IsNotNull(cut.Find(".overview")));
        Assert.Contains("yourapp.example.com", cut.Find(".head-meta").TextContent);
        Assert.DoesNotContain(link => link.GetAttribute("href")?.StartsWith(PageUrls.AddProject) is true, cut.FindAll("a"), "The sample takes no other environment.");
    }

    /// <summary>An alert's link opened while signed out: the project is a team's, so it asks them to sign in, and comes back.</summary>
    [TestMethod]
    public async Task AVisitor_Should_BeSentToSignIn_FromAnyOtherProjectsPage()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var projectId = Guid.NewGuid();
        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();
        navigationManager.NavigateTo($"{PageUrls.Projects}/{projectId}");

        Render<ProjectPage>(ctx, visitor, page => page.Add(p => p.ProjectId, projectId));

        var address = new Uri(navigationManager.Uri);
        Assert.EndsWith(PageUrls.SignIn, address.AbsolutePath);
        Assert.Contains($"return-url={Uri.EscapeDataString($"{PageUrls.Projects.TrimStart('/')}/{projectId}")}", address.Query);
    }

    /// <summary>The history and the SLA's month download as files, by address rather than through a controller: the sample's for a visitor.</summary>
    [TestMethod]
    public async Task AVisitor_Should_DownloadTheSamplesHistoryAndSla()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var http = ctx.Services.GetRequiredService<HttpClient>();

        using var history = await http.GetAsync($"{IMonitoringsController.ExportHistoryUri}/{MonitoringSample.ProjectId}/csv", TestContext.CancellationToken);
        Assert.AreEqual("text/csv", history.Content.Headers.ContentType!.MediaType);
        Assert.EndsWith(".csv", history.Content.Headers.ContentDisposition!.FileNameStar!);
        Assert.IsNotEmpty(await history.Content.ReadAsStringAsync(TestContext.CancellationToken));

        var month = DateTimeOffset.UtcNow.AddMonths(-1);
        using var sla = await http.GetAsync($"{IProjectSlaController.ExportPdfUri}/{MonitoringSample.ProjectId}/{month.Year}/{month.Month}", TestContext.CancellationToken);
        Assert.AreEqual("application/pdf", sla.Content.Headers.ContentType!.MediaType);
        Assert.StartsWith("%PDF", System.Text.Encoding.ASCII.GetString(await sla.Content.ReadAsByteArrayAsync(TestContext.CancellationToken))[..4]);
    }

    /// <summary>
    /// The switch each controller is registered as: the sample while nobody is signed in, or while its page is open, which a
    /// team with no project yet opens from the projects page; the team's own projects from the api otherwise.
    /// </summary>
    [TestMethod]
    public async Task TheControllers_Should_ServeTheSample_ToAVisitorAndOnItsPage_AndTheApiOtherwise()
    {
        ProjectDto own = new() { Id = Guid.NewGuid(), Name = "Orbit", License = new() { Kind = ProjectLicenseKind.Unknown } };
        var api = A.Fake<IProjectsController>();
        A.CallTo(() => api.GetProjects(A<string?>._, A<CancellationToken>._)).Returns([own]);

        StandInAuthenticationStateProvider authentication = new() { User = visitor };

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services =>
        {
            services.Replace(ServiceDescriptor.KeyedSingleton(MonitoringSample.ApiKey, api));
            services.Replace(ServiceDescriptor.Scoped<AuthenticationStateProvider>(_ => authentication));
        }).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var projects = ctx.Services.GetRequiredService<IProjectsController>();

        var sample = Assert.ContainsSingle(await projects.GetProjects(null, TestContext.CancellationToken));
        Assert.AreEqual(MonitoringSample.ProjectId, sample.Id, "A visitor gets the sample.");
        A.CallTo(api).MustNotHaveHappened();

        authentication.User = InATeam();
        Assert.AreEqual(own.Id, Assert.ContainsSingle(await projects.GetProjects(null, TestContext.CancellationToken)).Id, "Someone signed in gets the team's own.");

        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"/fa-IR{PageUrls.Projects}/{MonitoringSample.ProjectId}?tab=incidents");
        Assert.AreEqual("Your project", (await projects.GetProject(MonitoringSample.ProjectId, null, TestContext.CancellationToken)).Name, "The sample's page, in any language, is the sample's.");
        A.CallTo(() => api.GetProject(A<Guid>._, A<string?>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    /// <summary>
    /// The sample's status pages open for anyone, signed in or not, from the sample, without following, feeds or a link to its
    /// made-up app, which would leave it; every other page comes from the api.
    /// </summary>
    [TestMethod]
    public async Task TheSamplesStatusPages_Should_OpenForAnyone_AndEveryOtherPageComeFromTheApi()
    {
        var api = A.Fake<IPublicStatusController>();

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.KeyedSingleton(MonitoringSample.ApiKey, api))).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var page = Render<StatusPublicPage>(ctx, InATeam(), page => page.Add(p => p.Slug, MonitoringSamples.VisitorTestStatusSlug));

        page.WaitForAssertion(() => Assert.Contains("Website and sign-in", page.Markup), TimeSpan.FromSeconds(30));
        Assert.HasCount(1, page.FindAll("article.incident"), "Test's database incident is on its page.");
        Assert.IsEmpty(page.FindAll("[data-follow]"));
        Assert.DoesNotContain("summary.json", page.Markup);
        A.CallTo(api).MustNotHaveHappened();

        await ctx.Services.GetRequiredService<IPublicStatusController>().Get("orbit", "en-US", TestContext.CancellationToken);
        A.CallTo(() => api.Get("orbit", "en-US", A<CancellationToken>._)).MustHaveHappenedOnceExactly();
    }

    /// <summary>Signing out while the team's projects are still on their way: the visitor sees the sample, never the team's.</summary>
    [TestMethod]
    public async Task ATeamsProjects_ArrivingAfterSigningOut_Should_NotShowToTheVisitor()
    {
        // The controllers hand the team's call to the api and the visitor's to the sample.
        TaskCompletionSource<List<ProjectDto>> teams = new();
        var projects = A.Fake<IProjectsController>();
        A.CallTo(() => projects.GetProjects(A<string?>._, A<CancellationToken>._)).ReturnsNextFromSequence(
            teams.Task,
            Task.FromResult<List<ProjectDto>>([new() { Id = MonitoringSample.ProjectId, Name = "Your project", License = new() { Kind = ProjectLicenseKind.Unknown } }]));

        await using var server = new AppTestServer();
        await server.Build(configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Singleton(projects))).Start(TestContext.CancellationToken);
        await using var ctx = server.CreateBunitContext();

        var host = ctx.Render<CascadingValue<Task<AuthenticationState>>>(builder => builder
            .Add(p => p.Value, Task.FromResult(new AuthenticationState(InATeam())))
            .AddChildContent<ProjectsPage>());

        // The same page, signed out: a parameter update replaces them all, so the page is handed in again.
        host.Render(builder => builder
            .Add(p => p.Value, Task.FromResult(new AuthenticationState(visitor)))
            .AddChildContent<ProjectsPage>());
        host.WaitForAssertion(() => Assert.Contains("Your project", host.Markup), TimeSpan.FromSeconds(30));

        teams.SetResult([new() { Id = Guid.NewGuid(), Name = "Orbit", License = new() { Kind = ProjectLicenseKind.Unknown } }]);
        // Once the renderer has run what the team's answer resumed.
        await host.InvokeAsync(() => { });

        Assert.Contains("Your project", host.Markup);
        Assert.DoesNotContain("Orbit", host.Markup);
    }

    /// <summary>
    /// The sample tells one story at any hour it is opened, since it is built back from that hour: over the card's 30 days one
    /// outage, one announced maintenance and two parts failing for a while, and every month of the SLA's year keeping the promise;
    /// and its Test's database failing right now while the app answers. Both have their status page published.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void TheSample_Should_ShowOneOutageOneMaintenanceAndTwoPartialFailures_KeepItsPromiseEveryMonth_AndItsTestsDatabaseFailing()
    {
        foreach (var now in Enumerable.Range(0, 365 * 3).Select(step => new DateTimeOffset(2026, 1, 1, 1, 0, 0, TimeSpan.Zero).AddHours(step * 8)))
        {
            var visitors = MonitoringSamples.CreateForVisitors(now);
            var project = visitors[0];
            var days = MonitoringReads.Project(project, TimeZoneInfo.Utc, now).Last30Days;

            Assert.ContainsSingle(day => day.Tone is ProjectDayTone.Down, days, $"Outages on {now:g}");
            Assert.ContainsSingle(day => day.Tone is ProjectDayTone.Maintenance, days, $"Maintenance on {now:g}");
            Assert.AreEqual(2, days.Count(day => day.Tone is ProjectDayTone.Degraded), $"Partial failures on {now:g}");

            var sla = MonitoringReads.SlaReport(project, null, null, now);
            Assert.IsTrue(sla.Months.All(month => month.Availability is null or >= ProjectSlaSettingsDto.DefaultTargetPercent), $"A month below the promise on {now:g}");

            var test = MonitoringReads.Project(visitors[1], TimeZoneInfo.Utc, now);
            Assert.AreEqual(ProjectHealth.Degraded, test.Health, $"Test on {now:g}");
            Assert.AreEqual("Database", Assert.ContainsSingle(test.FailingChecks), $"Test on {now:g}");
            Assert.IsNotNull(test.OngoingIncident, $"Test on {now:g}");
            Assert.IsNotNull(MonitoringReads.Details(visitors[1], TimeZoneInfo.Utc, now).HomePageMs, $"Test's app not answering on {now:g}");
            Assert.IsTrue(visitors.All(environment => environment.StatusPage.IsPublished), $"A status page off on {now:g}");
        }
    }

    private static IRenderedComponent<TPage> Render<TPage>(BunitContext ctx, ClaimsPrincipal user, Action<ComponentParameterCollectionBuilder<TPage>>? parameters = null)
        where TPage : IComponent
        => ctx.Render<CascadingValue<Task<AuthenticationState>>>(builder => builder
            .Add(p => p.Value, Task.FromResult(new AuthenticationState(user)))
            .AddChildContent<TPage>(parameters ?? (_ => { })))
            .FindComponent<TPage>();

    private sealed class StandInAuthenticationStateProvider : AuthenticationStateProvider
    {
        public ClaimsPrincipal User { get; set; } = default!;

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(User));
    }
}
