using Bit.Fabric.Client.Core.Infrastructure.Services;
using Bit.Fabric.Tests.Features.Layout;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// The projects page as a visitor meets it (bitfabric-internal/specs/monitoring.md, Its menu item shows to everyone, and a
/// visitor sees a sample project): its menu item shows to everyone, and signed out the page shows the sample project, whose
/// page opens with every tab, rather than sending them to a sign-in page they didn't ask for.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class ProjectsUITests : AppPageTest
{
    [TestMethod]
    public async Task AVisitor_Should_FindProjectsInTheMenu_AndWalkEveryTabOfTheSampleProject()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await (await AppShellPage.MenuPage(Page, AppStrings.AppMenuProduct, AppStrings.MonitoringProjects)).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Projects}$"));
        var invitation = Page.Locator(".invitation");
        await Expect(invitation.GetByRole(AriaRole.Heading, new() { Name = "This is a sample of what you get" })).ToBeVisibleAsync();
        await Expect(invitation.GetByRole(AriaRole.Link, new() { Name = "Sign in" })).ToHaveAttributeAsync("href", new Regex("return-url=%2Fprojects"));
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.MonitoringAddAProject })).ToHaveCountAsync(0);
        // The invitation takes the tabs' place.
        await Expect(Page.Locator(".tabs")).ToHaveCountAsync(0);

        // One sample card, "Your project", its Test environment beside its Production.
        var card = Page.Locator(".project-card");
        await Expect(card).ToHaveCountAsync(1);
        await Expect(card).ToContainTextAsync("Your project");
        await Expect(card).ToContainTextAsync("Test");

        await Page.Locator(".project-card .card-link").ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Projects}/{MonitoringSample.ProjectId}/"));
        await Expect(Page.Locator(".overview")).ToBeVisibleAsync();
        await Expect(Page.Locator("nav.environments .environment")).ToHaveCountAsync(2);
        await Expect(Page.Locator(".head-meta").First).ToContainTextAsync("yourapp.example.com");

        (string Tab, string Shows)[] tabs =
        [
            (AppStrings.MonitoringAppMap, ".map-layout"),
            (AppStrings.MonitoringHistory, ".history"),
            (AppStrings.MonitoringIncidents, ".incidents"),
            (AppStrings.AppHomePerformance, ".panel"),
            (AppStrings.MonitoringScans, ".scans"),
            (AppStrings.MonitoringSla, ".sla"),
            (AppStrings.MonitoringLocations, ".network"),
            (AppStrings.MonitoringStatusPage, ".status-tab"),
            (AppStrings.MonitoringAlerts, ".alerts"),
            (AppStrings.MonitoringDeployments, ".deployments"),
            (AppStrings.Settings, ".settings")
        ];

        foreach (var (tab, shows) in tabs)
        {
            await Page.GetByRole(AriaRole.Tab, new() { Name = tab, Exact = true }).ClickAsync();
            await Expect(Page.Locator(shows).First).ToBeVisibleAsync();
        }

        // Every tab read the sample without a failure the app would show: a message box, or the error snack bar.
        await Expect(Page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
        await Expect(Page.GetByText("Bit.Fabric", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.MonitoringAddAnEnvironment })).ToHaveCountAsync(0);
    }

    /// <summary>An alert's link opened while signed out: the project is a team's, so it asks them to sign in, and comes back.</summary>
    [TestMethod]
    public async Task AVisitor_Should_BeSentToSignIn_FromAnotherProjectsPage()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var projectId = Guid.NewGuid();
        await Page.GotoAsync(new Uri(server.WebAppAddress, $"{PageUrls.Projects}/{projectId}").ToString());

        // Back to the page as it was opened, its language included.
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.SignIn}\\?return-url=([a-zA-Z-]+%2F)?projects%2F{projectId}$"));
    }
}
