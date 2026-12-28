using System.Security.Claims;
using Bit.Fabric.Client.Core.Components.Pages.Monitoring;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects;
using Bit.Fabric.Shared.Features.Projects.Dtos;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// A project's page and its environments (bitfabric-internal/specs/monitoring.md, Projects and environments), rendered in
/// memory against stand-ins of the projects and monitorings apis.
/// </summary>
[TestClass, TestCategory("UITest")]
public class ProjectEnvironmentsTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AProjectsPage_Should_ShowEachEnvironment_TheOpenOneCurrent_AndAddAnother()
    {
        var projectId = Guid.NewGuid();
        MonitoringDto production = new() { Id = Guid.NewGuid(), ProjectId = projectId, Name = "Orbit", Environment = "Production", Address = "https://orbit.example", Health = ProjectHealth.Operational, ConnectionStatus = ProjectConnectionStatus.Connected };
        MonitoringDto test = new() { Id = Guid.NewGuid(), ProjectId = projectId, Name = "Orbit (Test)", Environment = "Test", Address = "https://test.orbit.example", Health = ProjectHealth.Degraded, ConnectionStatus = ProjectConnectionStatus.Connected };
        ProjectDto orbit = new()
        {
            Id = projectId,
            Name = "Orbit",
            License = new() { Kind = ProjectLicenseKind.Licensed, State = LicenseState.InForce, Until = DateTimeOffset.UtcNow.AddDays(300) },
            Monitorings = [production, test]
        };

        var projects = A.Fake<IProjectsController>();
        A.CallTo(() => projects.GetProject(projectId, A<string?>._, A<CancellationToken>._)).Returns(orbit);
        var monitorings = A.Fake<IMonitoringsController>();
        A.CallTo(() => monitorings.GetMonitoring(test.Id, A<CancellationToken>._)).Returns(new MonitoringDetailsDto { Monitoring = test });

        await using var server = await StartServer(projects, monitorings);
        await using var ctx = server.CreateBunitContext();

        var cut = RenderSignedIn(ctx, projectId, test.Id);

        cut.WaitForAssertion(() => Assert.HasCount(2, cut.FindAll("nav.environments .environment")));
        var environments = cut.FindAll("nav.environments .environment");
        Assert.Contains("Production", environments[0].TextContent);
        Assert.AreEqual(PageUrls.ProjectEnvironment(projectId, production.Id), environments[0].GetAttribute("href"), "Another environment is a link to it.");
        Assert.IsNull(environments[0].GetAttribute("aria-current"));
        Assert.Contains("Test", environments[1].TextContent);
        Assert.AreEqual("page", environments[1].GetAttribute("aria-current"), "The open one is current.");
        Assert.IsNotNull(environments[1].QuerySelector(".environment-dot.tone-degraded"), "Each with its health.");
        Assert.Contains(link => link.TextContent.Contains("Add an environment") && link.GetAttribute("href") == $"{PageUrls.AddProject}?project={projectId}",
                        cut.FindAll("nav.environments a"), "A new environment joins this project.");
        Assert.Contains("Licensed until", cut.Markup, "The project's license beside its name.");
        Assert.Contains("test.orbit.example", cut.Find(".head-meta").TextContent, "The open environment's address.");

        A.CallTo(() => monitorings.GetMonitoring(test.Id, A<CancellationToken>._)).MustHaveHappenedOnceExactly();
        A.CallTo(() => monitorings.GetMonitoring(production.Id, A<CancellationToken>._)).MustNotHaveHappened();
    }

    /// <summary>
    /// bit Fabric's Test watching its own Production, 2026-11-29: the approval could no longer be read, and since its home page
    /// and public /health still said Healthy, its pill showed the same plain green dot as a connected one. Each pill keeps
    /// its health and says when its environment needs reconnecting or is disconnected, under the project's name, in the
    /// "Switch project" menu and on the project's card alike.
    /// </summary>
    [TestMethod]
    public async Task AnEnvironmentThatNeedsReconnectingOrIsDisconnected_Should_SaySoOnItsPill_UnderTheNameInTheSwitcherAndOnTheCard()
    {
        var projectId = Guid.NewGuid();
        MonitoringDto production = new() { Id = Guid.NewGuid(), ProjectId = projectId, Name = "Orbit", Environment = "Production", Address = "https://orbit.example", Health = ProjectHealth.Operational, ConnectionStatus = ProjectConnectionStatus.Connected };
        MonitoringDto test = new() { Id = Guid.NewGuid(), ProjectId = projectId, Name = "Orbit (Test)", Environment = "Test", Address = "https://test.orbit.example", Health = ProjectHealth.Operational, ConnectionStatus = ProjectConnectionStatus.ReconnectNeeded, ConnectionProblem = "The approval was withdrawn." };
        MonitoringDto staging = new() { Id = Guid.NewGuid(), ProjectId = projectId, Name = "Orbit (Staging)", Environment = "Staging", Address = "https://staging.orbit.example", Health = ProjectHealth.Operational, ConnectionStatus = ProjectConnectionStatus.Disconnected };
        ProjectDto orbit = new() { Id = projectId, Name = "Orbit", License = new() { Kind = ProjectLicenseKind.Unknown }, Monitorings = [production, test, staging] };

        var projects = A.Fake<IProjectsController>();
        A.CallTo(() => projects.GetProject(projectId, A<string?>._, A<CancellationToken>._)).Returns(orbit);
        A.CallTo(() => projects.GetProjects(A<string?>._, A<CancellationToken>._)).Returns([orbit]);
        var monitorings = A.Fake<IMonitoringsController>();
        A.CallTo(() => monitorings.GetMonitoring(production.Id, A<CancellationToken>._)).Returns(new MonitoringDetailsDto { Monitoring = production });

        await using var server = await StartServer(projects, monitorings);
        await using var ctx = server.CreateBunitContext();

        // Under the project's name.
        var cut = RenderSignedIn(ctx, projectId, production.Id);

        cut.WaitForAssertion(() => Assert.HasCount(3, cut.FindAll("nav.environments .environment")));
        AssertPills(cut.FindAll("nav.environments .environment"), "the project's page");

        // In the "Switch project" menu.
        cut.Find(".project-switcher button").Click();
        cut.WaitForAssertion(() => Assert.HasCount(1, cut.FindAll(".switcher-item")));
        AssertPills(cut.Find(".switcher-item").QuerySelectorAll(".switcher-environment"), "the switcher");

        // On the project's card, which draws its Production with every environment beside it.
        var card = ctx.Render<ProjectCard>(parameters => parameters.Add(p => p.Project, production).Add(p => p.Parent, orbit));
        AssertPills([.. orbit.Monitorings.Select(environment => card.Find($".project-line a[href='{PageUrls.ProjectEnvironment(projectId, environment.Id)}']"))], "the card");

        static void AssertPills(IReadOnlyList<AngleSharp.Dom.IElement> pills, string where)
        {
            Assert.HasCount(3, pills, where);

            Assert.Contains("Production", pills[0].TextContent);
            Assert.AreEqual("tone-ok", ToneOf(pills[0]), $"A connected one shows its health, on {where}.");
            Assert.IsNull(ConnectionOf(pills[0]), $"A connected one has nothing to say of its connection, on {where}.");

            Assert.Contains("Test", pills[1].TextContent);
            Assert.AreEqual("tone-ok", ToneOf(pills[1]), $"Its public /health still says it works, on {where}.");
            Assert.AreEqual("Needs reconnecting", ConnectionOf(pills[1]), $"Unlike a connected one, it says it needs reconnecting, on {where}.");

            Assert.Contains("Staging", pills[2].TextContent);
            Assert.AreEqual("tone-nodata", ToneOf(pills[2]), $"Nothing checks a disconnected one, on {where}.");
            Assert.AreEqual("Disconnected", ConnectionOf(pills[2]), $"It says it is disconnected, on {where}.");
        }
    }

    /// <summary>The health a pill's dot shows (See _monitoring.scss).</summary>
    internal static string? ToneOf(AngleSharp.Dom.IElement pill) => pill.QuerySelector(".environment-dot")?.ClassList.FirstOrDefault(name => name.StartsWith("tone-", StringComparison.Ordinal));

    /// <summary>What a pill says of its environment's connection: its mark's tooltip, which also names it for a screen reader.</summary>
    internal static string? ConnectionOf(AngleSharp.Dom.IElement pill) => pill.QuerySelector(".connection-mark")?.GetAttribute("title");

    [TestMethod]
    public async Task AProjectWithoutAnEnvironment_Should_OfferToWatchItsApp()
    {
        var projectId = Guid.NewGuid();
        ProjectDto contoso = new()
        {
            Id = projectId,
            Name = "Contoso back office",
            License = new() { Kind = ProjectLicenseKind.Licensed, State = LicenseState.EndingSoon, Until = DateTimeOffset.UtcNow.AddDays(12) },
            Monitorings = []
        };

        var projects = A.Fake<IProjectsController>();
        A.CallTo(() => projects.GetProject(projectId, A<string?>._, A<CancellationToken>._)).Returns(contoso);
        var monitorings = A.Fake<IMonitoringsController>();

        await using var server = await StartServer(projects, monitorings);
        await using var ctx = server.CreateBunitContext();

        var cut = RenderSignedIn(ctx, projectId);

        cut.WaitForAssertion(() => Assert.Contains("Watch its app", cut.Find(".no-environment").TextContent));
        Assert.IsEmpty(cut.FindAll("nav.environments .environment"));
        Assert.Contains("License ends", cut.Markup);
        Assert.Contains(link => link.GetAttribute("href") == $"{PageUrls.AddProject}?project={projectId}", cut.FindAll(".no-environment a"));
        A.CallTo(() => monitorings.GetMonitoring(A<Guid>._, A<CancellationToken>._)).MustNotHaveHappened();
    }

    /// <summary>
    /// A project that has every environment the page suggests: the field starts empty, and what the app says it is, which the
    /// server would take in its place, is taken too.
    /// </summary>
    [TestMethod]
    public async Task AFourthEnvironment_Should_BeNamedBeforeItsAppIsApproved()
    {
        var projectId = Guid.NewGuid();
        var projects = A.Fake<IProjectsController>();
        A.CallTo(() => projects.GetProject(projectId, A<string?>._, A<CancellationToken>._)).Returns(new ProjectDto
        {
            Id = projectId,
            Name = "Orbit",
            Monitorings = [.. new[] { "Production", "Test", "Staging" }.Select(environment => new MonitoringDto { Id = Guid.NewGuid(), ProjectId = projectId, Environment = environment })]
        });
        var monitorings = A.Fake<IMonitoringsController>();
        A.CallTo(() => monitorings.ProbeAddress(A<ProbeAddressRequestDto>._, A<CancellationToken>._)).Returns(new AddressProbeResultDto
        {
            Outcome = AddressProbeOutcome.Found,
            Address = "https://preview.orbit.example",
            ServerAddress = "https://preview.orbit.example",
            Environment = "Production"
        });

        await using var server = await StartServer(projects, monitorings);
        await using var ctx = server.CreateBunitContext();
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.AddProject}?project={projectId}&address=preview.orbit.example");

        var cut = RenderSignedIn<AddProjectPage>(ctx);

        cut.WaitForAssertion(() => Assert.AreEqual("true", cut.Find(".result button.inline-action").GetAttribute("aria-disabled"), "Its approval can be asked for without a name."));

        cut.FindAll(".result .name input")[^1].Input("Preview");
        cut.WaitForAssertion(() => Assert.AreNotEqual("true", cut.Find(".result button.inline-action").GetAttribute("aria-disabled")));
    }

    /// <summary>The page as someone of the project's team sees it: signed in, in a team.</summary>
    private static IRenderedComponent<ProjectPage> RenderSignedIn(BunitContext ctx, Guid projectId, Guid? monitoringId = null)
        => RenderSignedIn<ProjectPage>(ctx, page => page.Add(p => p.ProjectId, projectId).Add(p => p.MonitoringId, monitoringId));

    private static IRenderedComponent<TPage> RenderSignedIn<TPage>(BunitContext ctx, Action<ComponentParameterCollectionBuilder<TPage>>? parameters = null)
        where TPage : IComponent
    {
        ClaimsPrincipal user = new(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Ada"), new Claim(AppClaimTypes.TENANT_ID, Guid.NewGuid().ToString())], "Test"));

        return ctx.Render<CascadingValue<Task<AuthenticationState>>>(cascading => cascading
            .Add(p => p.Value, Task.FromResult(new AuthenticationState(user)))
            .AddChildContent<TPage>(parameters))
            .FindComponent<TPage>();
    }

    private async Task<AppTestServer> StartServer(IProjectsController projects, IMonitoringsController monitorings)
    {
        var server = new AppTestServer();

        await server.Build(configureTestWebAppServices: services =>
        {
            services.Replace(ServiceDescriptor.Singleton(projects));
            services.Replace(ServiceDescriptor.Singleton(monitorings));
        }).Start(TestContext.CancellationToken);

        return server;
    }
}
