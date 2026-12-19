using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// The parts of bitfabric.co every page sits in - the top bar with its sections, the page's title, the phone's menu sheet
/// and the bottom bar - found the way a visitor finds them. The bar mirrors the app's (See <see cref="AppShellPage"/>), so it
/// is found by the same classes (See LandingTopBar.razor, LandingTopBarSheet.razor and LandingNavBar.razor).
/// </summary>
public static class LandingShellPage
{
    public static ILocator TopBar(IPage page) => page.Locator(".top-bar");

    /// <summary>The bar's sections, which a phone moves into the sheet (See <see cref="OpenSheet"/>).</summary>
    public static ILocator MainMenu(IPage page) => TopBar(page).Locator("nav.sections");

    /// <summary>A section with a menu of pages, such as Company.</summary>
    public static ILocator Section(IPage page, string text) => MainMenu(page).GetByRole(AriaRole.Button, new() { Name = text, Exact = true });

    /// <summary>A section that is one page, Pricing.</summary>
    public static ILocator SectionLink(IPage page, string text) => MainMenu(page).GetByRole(AriaRole.Link, new() { Name = text, Exact = true });

    /// <summary>The menu of the section open now; the others wait in the page, hidden.</summary>
    public static ILocator SectionMenu(IPage page) => page.Locator(".section-callout:visible");

    /// <summary>Opens a section's menu the way a mouse does, by pointing at it, and gives the page in it.</summary>
    public static async Task<ILocator> MenuPage(IPage page, string section, string text)
    {
        await Section(page, section).HoverAsync();
        await Assertions.Expect(SectionMenu(page)).ToBeVisibleAsync();

        return AppShellPage.Tile(SectionMenu(page), text);
    }

    /// <summary>A link at the bar's end, such as Sign in or Get started.</summary>
    public static ILocator TopBarLink(IPage page, string text) => TopBar(page).GetByRole(AriaRole.Link, new() { Name = text, Exact = true });

    /// <summary>The phone's menu, which rises from the bottom with a card per section.</summary>
    public static ILocator Sheet(IPage page) => page.Locator(".sheet");

    /// <summary>A card in the sheet: a section, which opens its pages in the sheet, or Pricing, which is a page.</summary>
    public static ILocator SheetCard(IPage page, string text) => Sheet(page).GetByRole(AriaRole.Button).Or(Sheet(page).GetByRole(AriaRole.Link)).Filter(new() { Has = page.GetByText(text, new() { Exact = true }) });

    /// <summary>A link at the sheet's foot: Get started and Sign in.</summary>
    public static ILocator SheetFootLink(IPage page, string text) => page.Locator(".sheet-panel").GetByRole(AriaRole.Link, new() { Name = text, Exact = true });

    public static async Task OpenSheet(IPage page)
    {
        await TopBar(page).GetByRole(AriaRole.Button, new() { Name = LandingStrings.OpenNavigationMenuTitle, Exact = true }).ClickAsync();
        await Assertions.Expect(Sheet(page)).ToBeVisibleAsync();
    }

    /// <summary>The bar at the bottom of a phone's screen, which is there only at the top of a page.</summary>
    public static ILocator BottomBar(IPage page) => page.Locator(".bottom-bar");

    /// <summary>The page's title, which the header shows under the bar.</summary>
    public static ILocator PageHeading(IPage page) => page.Locator(".page-title").GetByRole(AriaRole.Heading, new() { Level = 1 });

    /// <summary>
    /// What a visitor sees around any page of the site: its sections, Sign in, which leads into the app, and Get started.
    /// </summary>
    public static async Task ExpectTheSitesShell(IPage page, Uri appAddress)
    {
        await Assertions.Expect(TopBarLink(page, LandingStrings.Home)).ToBeVisibleAsync();
        await Assertions.Expect(Section(page, LandingStrings.AppMenuProduct)).ToBeVisibleAsync();
        await Assertions.Expect(SectionLink(page, LandingStrings.Pricing)).ToBeVisibleAsync();
        await Assertions.Expect(Section(page, "Workbench")).ToBeVisibleAsync();
        await Assertions.Expect(Section(page, LandingStrings.AppMenuCompany)).ToBeVisibleAsync();
        // Compare and AI agents stay out of the bar, their pages linked from the others'
        await Assertions.Expect(Section(page, LandingStrings.Compare)).ToHaveCountAsync(0);
        await Assertions.Expect(Section(page, LandingStrings.ForHubName)).ToHaveCountAsync(0);

        await Assertions.Expect(TopBarLink(page, LandingStrings.SignIn)).ToHaveAttributeAsync("href", new Regex($"^{Regex.Escape(appAddress.ToString())}.*{LandingRoutes.SignIn}$"));
        await Assertions.Expect(TopBarLink(page, LandingStrings.AppHomeGetStarted)).ToBeVisibleAsync();
    }
}
