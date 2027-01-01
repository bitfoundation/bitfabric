namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// The parts of the app every page sits in - the top bar with its sections and the account menu, the page's title, the
/// phone's menu sheet, the bottom bar and the AI chat launcher - found the way a user finds them, so a scenario reads as
/// what the user does.
/// <para>
/// The bar, its menus, the sheet and the account menu's callout are found by the classes the app gives them (See
/// AppTopBar.razor, AppTopBarSheet.razor, NavBar.razor and AppMenu.razor), not by bit BlazorUI's internal ones, which
/// change without notice.
/// </para>
/// </summary>
public static class AppShellPage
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

    /// <summary>
    /// A page in a menu or in the sheet, by its name: its link's own name goes on with the line under it, which says what
    /// the page gives.
    /// </summary>
    public static ILocator Tile(ILocator scope, string text) => scope.GetByRole(AriaRole.Link).Filter(new() { Has = scope.Page.GetByText(text, new() { Exact = true }) });

    /// <summary>
    /// The middle of a page's name is level with the middle of its icon. Both are read at once, since the menu moves
    /// while it opens.
    /// </summary>
    public static async Task ExpectTheNameLevelWithItsIcon(ILocator tile, string text)
    {
        var name = await tile.GetByText(text, new() { Exact = true }).ElementHandleAsync();
        var distance = await tile.Locator(".mark").EvaluateAsync<double>("""
            (icon, name) => {
                const middle = element => { const box = element.getBoundingClientRect(); return box.top + box.height / 2; };
                return middle(name) - middle(icon);
            }
            """, name);

        Assert.AreEqual(0, distance, 1, $"{text} is off its icon's middle.");
    }

    /// <summary>Opens a section's menu the way a mouse does, by pointing at it, and gives the page in it.</summary>
    public static async Task<ILocator> MenuPage(IPage page, string section, string text)
    {
        await Section(page, section).HoverAsync();
        await Assertions.Expect(SectionMenu(page)).ToBeVisibleAsync();

        return Tile(SectionMenu(page), text);
    }

    /// <summary>A button or link at the bar's end whose name no other there has, such as Sign in, Projects or Get started.</summary>
    public static ILocator TopBarButton(IPage page, string text) => TopBar(page).GetByRole(AriaRole.Button, new() { Name = text, Exact = true });

    public static ILocator TopBarLink(IPage page, string text) => TopBar(page).GetByRole(AriaRole.Link, new() { Name = text, Exact = true });

    /// <summary>The phone's menu, which rises from the bottom with a card per section.</summary>
    public static ILocator Sheet(IPage page) => page.Locator(".sheet");

    /// <summary>A card in the sheet: a section, which opens its pages in the sheet, or Pricing, which is a page.</summary>
    public static ILocator SheetCard(IPage page, string text) => Sheet(page).GetByRole(AriaRole.Button).Or(Sheet(page).GetByRole(AriaRole.Link)).Filter(new() { Has = page.GetByText(text, new() { Exact = true }) });

    /// <summary>A button at the sheet's foot: Get started, and Sign in for a visitor.</summary>
    public static ILocator SheetFootButton(IPage page, string text) => page.Locator(".sheet-panel").GetByRole(AriaRole.Button, new() { Name = text, Exact = true });

    public static async Task OpenSheet(IPage page)
    {
        await TopBarButton(page, AppStrings.OpenNavigationMenuTitle).ClickAsync();
        await Assertions.Expect(Sheet(page)).ToBeVisibleAsync();
    }

    /// <summary>The bar at the bottom of a phone's screen, which is there only at the top of a page.</summary>
    public static ILocator BottomBar(IPage page) => page.Locator(".app-bottom-bar");

    /// <summary>The sign in popup, which keeps the visitor on the page they are on.</summary>
    public static ILocator SignInPopup(IPage page) => page.Locator(".header-stack");

    /// <summary>The tenant the user is signed into, shown under their name on the account menu's button.</summary>
    public static ILocator CurrentTenant(IPage page) => TopBar(page).Locator(".current-tenant");

    /// <summary>The page's title, which the header shows under the bar.</summary>
    public static ILocator PageHeading(IPage page) => page.Locator(".page-title").GetByRole(AriaRole.Heading, new() { Level = 1 });

    /// <summary>
    /// The button that opens the account menu. Its name is the signed in user's display name, with their team's after it, or
    /// <see cref="AppStrings.AccountMenuTitle"/> for a visitor.
    /// </summary>
    public static ILocator AccountMenuButton(IPage page, string name) => TopBar(page).GetByRole(AriaRole.Button, new() { NameRegex = new($"^{Regex.Escape(name)}(, .+)?$") });

    public static ILocator AccountMenu(IPage page) => page.Locator(".app-menu-callout");

    public static async Task OpenAccountMenu(IPage page, string accountMenuButtonName)
    {
        await AccountMenuButton(page, accountMenuButtonName).ClickAsync();
        await Assertions.Expect(AccountMenu(page)).ToBeVisibleAsync();
    }

    public static ILocator AccountMenuButtonNamed(IPage page, string text) => AccountMenu(page).GetByRole(AriaRole.Button, new() { Name = text, Exact = true });

    public static ILocator ThemeChoice(IPage page, string text) => AccountMenu(page).GetByRole(AriaRole.Radio, new() { Name = text, Exact = true });

    public static ILocator AccountMenuLink(IPage page, string text) => AccountMenu(page).GetByRole(AriaRole.Link, new() { Name = text, Exact = true });

    public static ILocator AiChatLauncher(IPage page) => page.GetByRole(AriaRole.Button, new() { Name = AppStrings.AiChatPanelTitle, Exact = true });

    public static async Task SignOut(IPage page, string accountMenuButtonName)
    {
        await OpenAccountMenu(page, accountMenuButtonName);
        await AccountMenuButtonNamed(page, AppStrings.SignOut).ClickAsync();

        var confirmation = page.GetByRole(AriaRole.Alertdialog, new() { Name = AppStrings.SignOut });
        await confirmation.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignOut, Exact = true }).ClickAsync();
    }

    /// <summary>
    /// The bar's icons, bit BlazorUI's own chevrons among them, come from the icon set the theme sizes them for, and its font
    /// has loaded. The site's bar has the same parts (See <see cref="LandingShellPage"/>).
    /// </summary>
    public static async Task ExpectTheThemesIcons(IPage page)
    {
        var font = await MainMenu(page).Locator("i").First.EvaluateAsync<string>("""
            async icon => {
                await document.fonts.ready;
                const family = getComputedStyle(icon, '::before').fontFamily.replaceAll('"', '');
                const isLoaded = [...document.fonts].some(font => font.family.replaceAll('"', '') === family && font.status === 'loaded');
                return `${family}, ${isLoaded ? 'loaded' : 'not loaded'}`;
            }
            """);

        Assert.AreEqual("bit Fluent System Icons, loaded", font, "The font that draws the top bar's icons.");
    }

    /// <summary>
    /// What a visitor - nobody signed in - sees around any page: the site's sections, one sign in, Get started, and an
    /// account menu that belongs to nobody.
    /// </summary>
    public static async Task ExpectAVisitorsShell(IPage page)
    {
        await Assertions.Expect(AccountMenuButton(page, AppStrings.AccountMenuTitle)).ToBeVisibleAsync();

        await Assertions.Expect(TopBarLink(page, $"bit Fabric, {AppStrings.Home}")).ToBeVisibleAsync();
        await Assertions.Expect(Section(page, AppStrings.AppMenuProduct)).ToBeVisibleAsync();
        await Assertions.Expect(SectionLink(page, AppStrings.Pricing)).ToBeVisibleAsync();
        await Assertions.Expect(Section(page, "Workbench")).ToBeVisibleAsync();
        await Assertions.Expect(Section(page, AppStrings.AppMenuCompany)).ToBeVisibleAsync();
        // Management is for those who manage
        await Assertions.Expect(Section(page, AppStrings.Management)).ToHaveCountAsync(0);
        // One sign in, the popup: no link to the sign in page beside it
        await Assertions.Expect(TopBarButton(page, AppStrings.SignIn)).ToBeVisibleAsync();
        await Assertions.Expect(TopBarLink(page, AppStrings.SignIn)).ToHaveCountAsync(0);
        await Assertions.Expect(TopBarLink(page, AppStrings.AppHomeGetStarted)).ToBeVisibleAsync();

        await Assertions.Expect(TopBarLink(page, AppStrings.MonitoringProjects)).ToHaveCountAsync(0);
        await Assertions.Expect(CurrentTenant(page)).ToHaveCountAsync(0);
    }
}
