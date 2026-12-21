using Boilerplate.WorkbenchTests.Features.Showcases;

namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>
/// The Workbench's sections reach each other: every section, a page's own view included, has the same header, whose
/// switcher names the section the user is in and opens every section, on a desktop and on a phone alike.
/// </summary>
[TestClass, TestCategory("UITest")]
public class SectionNavigationUITests : WorkbenchPageTest
{
    private ILocator Header => Page.Locator("header.shell-header");

    private ILocator Switcher => Header.Locator(".section-menu button").First;

    private ILocator Menu => Page.GetByRole(AriaRole.Menu);

    private async Task Open(string path)
    {
        await Page.GotoAsync(new Uri(Server.Address, path).ToString());
        await WaitUntilInteractive();
    }

    /// <summary>Goes to another section, by where it starts, through the switcher, which names the current one.</summary>
    private async Task GoTo(string current, string sectionUrl)
    {
        await Expect(Switcher).ToHaveTextAsync(current);
        await Press(Switcher);
        await Press(Menu.Locator($"[role='menuitemradio'][href='{sectionUrl}']"));
    }

    [TestMethod, OnADesktopAndAPhone]
    public async Task TheHeader_Should_LeadFromEverySectionToTheNextAndItsLogoHome(WorkbenchSurface surface)
    {
        await Open(WorkbenchUrls.Home);

        await GoTo(WorkbenchStrings.Home, WorkbenchUrls.Boards);

        await Expect(Page).ToHaveURLAsync(new Regex($"{WorkbenchUrls.Boards}$"));
        await WaitUntilInteractive();

        await GoTo(WorkbenchStrings.Boards, WorkbenchUrls.Progress);

        await Expect(Page).ToHaveURLAsync(new Regex($"{WorkbenchUrls.Progress}$"));
        await WaitUntilInteractive();

        // The Pages section starts on the first page.
        await GoTo(WorkbenchStrings.Progress, WorkbenchUrls.Pages);

        await Expect(Page).ToHaveURLAsync(new Regex($"/pages/{WorkbenchPageCatalog.Pages[0].Key}"));
        await WaitForViews();
        await Expect(Switcher).ToHaveTextAsync(WorkbenchStrings.Pages);

        await Press(Header.Locator("a.brand"));

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.HomeAgentHeadline, Level = 1 })).ToBeVisibleAsync();
    }

    [TestMethod, OnPhones]
    public async Task TheHeader_Should_FitEverySectionsScreen(WorkbenchSurface surface)
    {
        foreach (var path in new[] { WorkbenchUrls.Home, WorkbenchUrls.Boards, WorkbenchUrls.Progress })
        {
            await Open(path);

            var width = await Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth");

            Assert.IsLessThanOrEqualTo(Page.ViewportSize!.Width, width, $"{path} scrolls sideways.");

            await Expect(Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.WorkbenchLanguage, Exact = true })).ToBeInViewportAsync();
            await Expect(Header.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.ToggleWorkbenchTheme, Exact = true })).ToBeInViewportAsync();
        }
    }
}
