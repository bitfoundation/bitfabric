using System.Text.RegularExpressions;
using System.Net.Http.Json;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Tests.Features.Identity;
using Bit.Fabric.Tests.Features.Layout;

namespace Bit.Fabric.Tests.Features.Growth;

/// <summary>The growth page in a browser, as the global admin reaches it (bitfabric-internal/specs/growth.md).</summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class GrowthPageUITests : AppPageTest
{
    /// <summary>The seeded user is the global admin: the page is in its navigation, and opens with its figures.</summary>
    [TestMethod]
    public async Task TheGlobalAdmin_Should_OpenTheGrowthPage_FromTheNavigation()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        // A project made today, asked for as bit new asks, so the page has a figure whatever else the shared database holds.
        using (var api = server.CreateRawHttpClient())
        {
            using var trial = await api.PostAsJsonAsync("api/v1/License/Trial", new TrialLicenseRequestDto { Project = Guid.NewGuid(), Name = "Contoso", Commit = "0123456789abcdef0123456789abcdef01234567" }, TestContext.CancellationToken);
            trial.EnsureSuccessStatusCode();
        }

        await SignInPanelUtils.SignIn(Page, server, TestData.DefaultTestEmail, TestData.DefaultTestPassword, TestData.DefaultTestFullName);

        await AppShellPage.OpenAccountMenu(Page, TestData.DefaultTestFullName);
        await AppShellPage.AccountMenuButtonNamed(Page, AppStrings.Management).ClickAsync();
        await AppShellPage.AccountMenuLink(Page, AppStrings.GrowthTitle).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Growth}$"));
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.GrowthTitle);
        await Expect(Page.Locator(".hero-value")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Radio, new() { Name = AppStrings.GrowthYear, Exact = true })).ToBeVisibleAsync();
    }

    /// <summary>The Projects tab lists a project made today as a card, under the period picked above the tabs.</summary>
    [TestMethod]
    public async Task TheProjectsTab_Should_ShowAProjectMadeToday()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        var name = $"Contoso.App{Guid.NewGuid():N}"[..24];

        using (var api = server.CreateRawHttpClient())
        {
            using var trial = await api.PostAsJsonAsync("api/v1/License/Trial", new TrialLicenseRequestDto { Project = Guid.NewGuid(), Name = name, Commit = "0123456789abcdef0123456789abcdef01234567" }, TestContext.CancellationToken);
            trial.EnsureSuccessStatusCode();
        }

        await SignInPanelUtils.SignIn(Page, server, TestData.DefaultTestEmail, TestData.DefaultTestPassword, TestData.DefaultTestFullName);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Growth).ToString());

        await Page.GetByRole(AriaRole.Radio, new() { Name = AppStrings.GrowthWeek, Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.GrowthProjects }).ClickAsync();

        var card = Page.Locator("article.project").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = name }) });
        await Expect(card).ToBeVisibleAsync();
        await Expect(card).ToContainTextAsync(AppStrings.GrowthStateRunning);
    }
}
