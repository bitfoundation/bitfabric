//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// With the Sales module the menu AppMainMenu.razor declares is a bar at the top: a section opens a menu of its pages as the
/// pointer reaches it, a phone opens the sections in a sheet from the bottom, each of the store's pages opens from them,
/// and Management shows only to someone who may open one of its pages. Signed out, the account menu and the sheet's foot
/// are the way in, and the app's version sits at the bottom of both.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class SalesTopBarTests : AppPageTest
{
    private static readonly (string Name, string Url)[] comingSoon =
    [
        (AppStrings.NavMenuOrders, PageUrls.Orders),
        (AppStrings.NavMenuCustomers, PageUrls.Customers),
        (AppStrings.NavMenuPayments, PageUrls.Payments),
        (AppStrings.NavMenuDiscounts, PageUrls.Discounts),
        (AppStrings.NavMenuReports, PageUrls.Reports)
    ];

    [TestMethod]
    public async Task OnADesktop_TheBar_Should_OpenTheStoreAndGoToEachOfItsPages()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(1366, 800);
        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Section(AppStrings.NavMenuCompany)).ToBeVisibleAsync();
        await Expect(Section(AppStrings.Management)).ToHaveCountAsync(0);
        await Expect(Page.Locator(".section-callout .tile-wrap")).ToHaveCountAsync(0);

        foreach (var (name, url) in comingSoon)
        {
            await Tile(await OpenSection(AppStrings.NavMenuStore), name).ClickAsync();

            await ExpectTheComingSoonPage(name, url);
            await Expect(SectionMenu()).ToHaveCountAsync(0);
            await Expect(Section(AppStrings.NavMenuStore)).ToHaveClassAsync(new Regex(@"\bcurrent\b"));
        }

        // Signed out, the bar has no Sign in of its own, nor a tenant: the account menu's one Sign in opens the dialog, and
        // the arrow at its end the sign-in page.
        await Expect(Page.Locator(".top-bar").GetByRole(AriaRole.Link, new() { Name = AppStrings.SignIn, Exact = true })).ToHaveCountAsync(0);
        await Expect(Page.Locator(".top-bar .tenant")).ToHaveCountAsync(0);
        await Page.Locator("header .app-menu .bit-drm-btn").ClickAsync();
        var menu = Page.Locator(".app-menu-callout");
        await Expect(menu.GetByRole(AriaRole.Link, new() { Name = AppStrings.OpenSignInPage, Exact = true })).ToHaveAttributeAsync("href", new Regex($"{PageUrls.SignIn}\\?return-url="));
        await Expect(menu.Locator(".menu-version")).ToHaveTextAsync(new Regex(@"\d"));
        await menu.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }).ClickAsync();
        await Expect(SignInDialog()).ToBeVisibleAsync();

        // The seeded test account, the global admin, may open Management's pages.
        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
        await Expect(Section(AppStrings.Management)).ToBeVisibleAsync();
        //#if (multitenant == true)
        // The tenant signed into shows next to the logo, a link to the tenants page.
        await Expect(Page.Locator(".top-bar .tenant")).ToHaveAttributeAsync("href", new Regex($"{PageUrls.ManageMyTenants}$"));
        await Expect(Page.Locator(".top-bar .tenant")).ToHaveTextAsync(new Regex(@"\S"));
        //#endif

        await Tile(await OpenSection(AppStrings.Management), AppStrings.OAuthClients).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.OAuthClients}$"));
    }

    [TestMethod]
    public async Task OnAPhone_TheMenu_Should_RiseFromTheBottom_AndOpenTheStoresPages()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(390, 844);
        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();
        var home = Page.Url;

        await Expect(Page.Locator(".top-bar nav.sections")).ToBeHiddenAsync();
        // The sheet is built as it first opens.
        await Expect(Sheet()).ToHaveCountAsync(0);

        await OpenSheet();
        // A card per section, which says what it gives.
        await Expect(SheetCard(AppStrings.NavMenuStoreLine)).ToBeVisibleAsync();
        await Expect(SheetCard(AppStrings.Management)).ToHaveCountAsync(0);

        // The device's back button walks out the way the sheet came: from a section to the cards, then out of the sheet.
        await SheetCard(AppStrings.NavMenuStore).ClickAsync();
        await Expect(Tile(Sheet(), AppStrings.NavMenuOrders)).ToBeVisibleAsync();
        await Page.GoBackAsync();
        await Expect(SheetCard(AppStrings.NavMenuCompany)).ToBeVisibleAsync();
        // The panel gives the browser its step for the next Back a moment after it has answered this one
        await Page.WaitForTimeoutAsync(1_000);
        await Page.GoBackAsync();
        await Expect(Sheet()).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(home);

        await OpenSheet();
        await SheetCard(AppStrings.NavMenuStore).ClickAsync();
        await Tile(Sheet(), AppStrings.NavMenuDiscounts).ClickAsync();

        await ExpectTheComingSoonPage(AppStrings.NavMenuDiscounts, PageUrls.Discounts);
        await Expect(Sheet()).ToHaveCountAsync(0);

        // Back from the page picked returns to the page the sheet opened on, with the sheet closed, and the app shows it.
        await Page.GoBackAsync();
        await Expect(Page).ToHaveURLAsync(home);
        await Expect(Page.GetByText(AppStrings.StoreHeroMessage)).ToBeVisibleAsync();
        await Expect(Sheet()).ToHaveCountAsync(0);

        // Signed out, the sheet's foot has Sign in, with the sign-in page's arrow at its end, above the app's version. Sign in
        // closes the sheet and opens the dialog over the page it was opened on.
        await OpenSheet();
        var foot = Page.Locator(".sheet-panel");
        await Expect(foot.GetByRole(AriaRole.Link, new() { Name = AppStrings.OpenSignInPage, Exact = true })).ToHaveAttributeAsync("href", new Regex($"{PageUrls.SignIn}\\?return-url="));
        await Expect(foot.Locator(".sheet-version")).ToHaveTextAsync(new Regex(@"\d"));
        await foot.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }).ClickAsync();
        await Expect(SignInDialog()).ToBeVisibleAsync();
        await Expect(Sheet()).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(home);
    }

    //#if (multitenant == true)
    [TestMethod]
    public async Task SomeoneInNoTenant_Should_BeLedToSelectOne()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(1366, 800);
        await MagicLinkSignInUtils.SignInViaMagicLinkOtp(Page, server, MagicLinkSignInUtils.NewTestEmail(), TestContext.CancellationToken);

        var tenant = Page.Locator(".top-bar .tenant");
        await Expect(tenant).ToHaveTextAsync(AppStrings.SelectATenant);
        await Expect(tenant).ToHaveAttributeAsync("href", new Regex($"{PageUrls.ManageMyTenants}$"));
    }
    //#endif

    private async Task ExpectTheComingSoonPage(string name, string url)
    {
        await Expect(Page).ToHaveURLAsync(new Regex($"{url}$"));
        await Expect(Page.Locator(".page-title").GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(name);
    }

    private ILocator Section(string text) => Page.Locator(".top-bar nav.sections").GetByRole(AriaRole.Button, new() { Name = text, Exact = true });

    /// <summary>The menu of the section open now: each is built as it first opens.</summary>
    private ILocator SectionMenu() => Page.Locator(".section-callout:visible");

    /// <summary>
    /// Opens a section's menu the way a mouse does, by pointing at it. A pointer that reaches the section before the app has
    /// taken over the prerendered bar opens nothing until it moves onto it again, so it moves off and back until the menu shows.
    /// </summary>
    private async Task<ILocator> OpenSection(string text)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromMinutes(1);

        while (true)
        {
            await Page.Mouse.MoveAsync(1, 1);
            await Section(text).HoverAsync();

            try
            {
                await SectionMenu().WaitForAsync(new() { Timeout = (float)TimeSpan.FromSeconds(5).TotalMilliseconds });
                return SectionMenu();
            }
            catch (TimeoutException) when (DateTimeOffset.UtcNow < deadline)
            {
            }
        }
    }

    /// <summary>A page in a menu or in the sheet, by its name: its link's own name goes on with its "Soon" mark and its line.</summary>
    private ILocator Tile(ILocator scope, string text) => scope.GetByRole(AriaRole.Link).Filter(new() { Has = Page.GetByText(text, new() { Exact = true }) });

    private ILocator Sheet() => Page.Locator(".sheet");

    /// <summary>The quick sign-in dialog SignInModalService opens, by its header.</summary>
    private ILocator SignInDialog() => Page.Locator("[role=dialog] .header-stack");

    private ILocator SheetCard(string text) => Sheet().GetByRole(AriaRole.Button).Or(Sheet().GetByRole(AriaRole.Link)).Filter(new() { Has = Page.GetByText(text, new() { Exact = true }) });

    private async Task OpenSheet()
    {
        await Page.Locator(".top-bar").GetByRole(AriaRole.Button, new() { Name = AppStrings.OpenNavigationMenuTitle, Exact = true }).ClickAsync();
        await Expect(Sheet()).ToBeVisibleAsync();
    }
}
