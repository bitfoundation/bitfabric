using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Client.Core.Infrastructure.Services;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Monitoring;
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
        Assert.Contains("Your app", card.TextContent);
        Assert.IsNotNull(card.QuerySelector($"a[href^='{PageUrls.Projects}/{MonitoringSample.ProjectId}/']"), "It opens the sample's own page.");
        Assert.Contains("Test", card.TextContent, "Its Test environment beside its Production.");

        Assert.Contains("This is a sample of what you get", cut.Find(".invitation").TextContent);
        Assert.Contains("return-url=%2Fprojects", cut.Find(".invitation a").GetAttribute("href"));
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
        Assert.Contains("Your app", cut.Find(".sample .project-card").TextContent);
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
        Assert.AreEqual("Your app", (await projects.GetProject(MonitoringSample.ProjectId, null, TestContext.CancellationToken)).Name, "The sample's page, in any language, is the sample's.");
        A.CallTo(() => api.GetProject(A<Guid>._, A<string?>._, A<CancellationToken>._)).MustNotHaveHappened();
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
