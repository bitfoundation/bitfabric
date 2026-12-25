using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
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
            using var trial = await api.PostAsJsonAsync("api/v1/License/Trial", new TrialLicenseRequestDto { Project = Guid.NewGuid(), Name = "Contoso", Commit = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(20)) }, TestContext.CancellationToken);
            trial.EnsureSuccessStatusCode();
        }

        var admin = await TestUser.Create(server, TestContext.CancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, TestContext.CancellationToken);
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, TestContext.CancellationToken);

        await (await AppShellPage.MenuPage(Page, AppStrings.Management, AppStrings.GrowthTitle)).ClickAsync();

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
            using var trial = await api.PostAsJsonAsync("api/v1/License/Trial", new TrialLicenseRequestDto { Project = Guid.NewGuid(), Name = name, Commit = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(20)) }, TestContext.CancellationToken);
            trial.EnsureSuccessStatusCode();
        }

        var admin = await TestUser.Create(server, TestContext.CancellationToken);
        await using var grant = await TestAccountUtils.GrantGlobalAdmin(server, admin.Id, TestContext.CancellationToken);
        await MagicLinkSignInUtils.SignInAgainViaMagicLinkOtp(Page, server, admin.Email, TestContext.CancellationToken);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Growth).ToString());

        await Page.GetByRole(AriaRole.Radio, new() { Name = AppStrings.GrowthWeek, Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.GrowthProjects }).ClickAsync();

        var card = Page.Locator("article.project").Filter(new() { Has = Page.GetByRole(AriaRole.Heading, new() { Name = name }) });
        await Expect(card).ToBeVisibleAsync();
        await Expect(card).ToContainTextAsync(AppStrings.GrowthStateRunning);
    }
}
