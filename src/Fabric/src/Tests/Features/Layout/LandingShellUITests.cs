using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.Tests.Features.Growth;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// bitfabric.co's shell as a visitor goes through it - the top bar and its menus, the phone's menu sheet and bottom bar and
/// the page's title - which mirrors the app's (See <see cref="AppShellUITests"/>), with Sign in leading into the app.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class LandingShellUITests : AppPageTest
{
    [TestMethod]
    public async Task NavigatingThroughTheSite_Should_KeepTheHeaderInStep_WithThePageShown()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Expect(Page).ToHaveTitleAsync(LandingStrings.HomePageTitle);
        await ExpectTheHomePagesHeading();
        await Page.WaitForBlazorInteractive();
        await AppShellPage.ExpectTheThemesIcons(Page);

        await (await LandingShellPage.MenuPage(Page, LandingStrings.AppMenuCompany, LandingStrings.About)).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.About}$"));
        await Expect(Page).ToHaveTitleAsync(LandingStrings.AboutBitFabricPageTitle);
        await ExpectTheAboutPagesHeading();
        // The page picked closes its menu, and its section is marked as the one shown
        await Expect(LandingShellPage.SectionMenu(Page)).ToBeHiddenAsync();
        await Expect(LandingShellPage.Section(Page, LandingStrings.AppMenuCompany)).ToHaveClassAsync(new Regex(@"\bcurrent\b"));
        await Expect(await LandingShellPage.MenuPage(Page, LandingStrings.AppMenuCompany, LandingStrings.About)).ToHaveAttributeAsync("aria-current", "page");

        await AppShellPage.Tile(LandingShellPage.SectionMenu(Page), LandingStrings.Terms).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.Terms}$"));
        await Expect(Page).ToHaveTitleAsync(LandingStrings.TermsPageTitle);
        await Expect(LandingShellPage.PageHeading(Page)).ToHaveTextAsync(LandingStrings.Terms);
        await Expect(await LandingShellPage.MenuPage(Page, LandingStrings.AppMenuCompany, LandingStrings.Terms)).ToHaveAttributeAsync("aria-current", "page");
        await Expect(AppShellPage.Tile(LandingShellPage.SectionMenu(Page), LandingStrings.About)).Not.ToHaveAttributeAsync("aria-current", "page");

        // Pricing is a page of its own, right on the bar
        await LandingShellPage.SectionLink(Page, LandingStrings.Pricing).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.Pricing}$"));
        await Expect(LandingShellPage.SectionLink(Page, LandingStrings.Pricing)).ToHaveAttributeAsync("aria-current", "page");
        await Expect(LandingShellPage.Section(Page, LandingStrings.AppMenuCompany)).Not.ToHaveClassAsync(new Regex(@"\bcurrent\b"));

        await Page.GoBackAsync();

        // Back again once the terms are on screen, as a visitor would: until then Blazor is still asking the router about
        // the first Back, and a Back pressed meanwhile takes that same step again
        await Expect(LandingShellPage.PageHeading(Page)).ToHaveTextAsync(LandingStrings.Terms);
        await Expect(LandingShellPage.SectionLink(Page, LandingStrings.Pricing)).Not.ToHaveAttributeAsync("aria-current", "page");

        await Page.GoBackAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.About}$"));
        // The header lets go of the terms' title
        await ExpectTheAboutPagesHeading();
        await LandingShellPage.ExpectTheSitesShell(Page, server.AppServer.WebAppAddress);
    }

    /// <summary>
    /// On a phone the bar's sections move into a sheet that rises from the bottom, one level at a time: a card per section
    /// that says what it gives, then the pages of the one tapped (bitfabric-internal/specs/app-shell.md, Horizon), and the
    /// device's back button leaves it one level at a time. The sheet draws nothing before it first opens.
    /// </summary>
    [TestMethod]
    public async Task OnAPhone_TheMenu_Should_RiseFromTheBottom_AndTakeTheVisitorToThePagePicked()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(412, 915);
        await Page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(LandingShellPage.MainMenu(Page)).ToBeHiddenAsync();
        await Expect(LandingShellPage.Sheet(Page)).ToHaveCountAsync(0);
        var home = Page.Url;

        // The device's back button walks out the way the sheet came: from a section to the cards, then out of the sheet
        await LandingShellPage.OpenSheet(Page);
        await LandingShellPage.SheetCard(Page, LandingStrings.AppMenuCompany).ClickAsync();
        await Expect(AppShellPage.Tile(LandingShellPage.Sheet(Page), LandingStrings.About)).ToBeVisibleAsync();
        await Page.GoBackAsync();
        await Expect(LandingShellPage.SheetCard(Page, LandingStrings.AppMenuCompanyGives)).ToBeVisibleAsync();
        await Page.GoBackAsync();
        await Expect(LandingShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(home);

        // Sign in, at the sheet's foot, leads into the app
        await LandingShellPage.OpenSheet(Page);
        await Expect(LandingShellPage.SheetFootLink(Page, LandingStrings.SignIn)).ToHaveAttributeAsync("href", new Regex($"^{Regex.Escape(server.AppServer.WebAppAddress.ToString())}.*{LandingRoutes.SignIn}$"));

        await LandingShellPage.SheetCard(Page, LandingStrings.AppMenuCompany).ClickAsync();
        await AppShellPage.Tile(LandingShellPage.Sheet(Page), LandingStrings.About).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.About}$"));
        await ExpectTheAboutPagesHeading();
        await Expect(LandingShellPage.Sheet(Page)).ToHaveCountAsync(0);

        // Back from the page picked returns to the page the sheet opened on, with the sheet closed
        await Page.GoBackAsync();
        await Expect(Page).ToHaveURLAsync(home);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = LandingStrings.AboutTitle })).ToHaveCountAsync(0);
        await Expect(LandingShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Page.GoForwardAsync();
        await ExpectTheAboutPagesHeading();

        // The page shown, picked again, only closes the sheet, which leaves nothing behind in the history
        await LandingShellPage.OpenSheet(Page);
        await LandingShellPage.SheetCard(Page, LandingStrings.AppMenuCompany).ClickAsync();
        await AppShellPage.Tile(LandingShellPage.Sheet(Page), LandingStrings.About).ClickAsync();
        await Expect(LandingShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(new Regex($"{LandingRoutes.About}$"));
        await Page.GoBackAsync();
        await Expect(Page).ToHaveURLAsync(home);
    }

    /// <summary>
    /// The site counts the pages read, each by its route and once: not the page the server draws first, nor an opened sheet,
    /// which leaves entries of the same page in the history (bitfabric-internal/specs/growth.md, Business metrics).
    /// </summary>
    [TestMethod, DoNotParallelize]
    public async Task EachPageAVisitReads_Should_BeCountedOnce_ByItsRoute()
    {
        using var recorder = new MetricRecorder("site.page_views");

        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(412, 915);
        await Page.GotoAsync(server.Address.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await LandingShellPage.OpenSheet(Page);
        await LandingShellPage.SheetCard(Page, LandingStrings.AppMenuCompany).ClickAsync();
        await AppShellPage.Tile(LandingShellPage.Sheet(Page), LandingStrings.About).ClickAsync();
        await ExpectTheAboutPagesHeading();

        Assert.AreSequenceEqual(["site.page_views site.route=/", $"site.page_views site.route={LandingRoutes.About}"], recorder.AllTags);
    }

    /// <summary>
    /// On a phone the bottom bar is there at the top of a page, and slides away as the page scrolls down; it comes back as
    /// the page returns to its top (bitfabric-internal/specs/app-shell.md, Horizon).
    /// </summary>
    [TestMethod]
    public async Task OnAPhone_TheBottomBar_Should_LeaveAsThePageScrollsDown_AndComeBackAtTheTop()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(412, 915);
        await Page.GotoAsync(new Uri(server.Address, LandingRoutes.Features).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var bottomBar = LandingShellPage.BottomBar(Page);
        await Expect(bottomBar).ToBeInViewportAsync(new() { Ratio = 1 });

        await Page.Mouse.MoveAsync(206, 450);
        await Page.Mouse.WheelAsync(0, 1200);
        await Expect(bottomBar).Not.ToBeInViewportAsync();
        // The top bar stays
        await Expect(LandingShellPage.TopBar(Page)).ToBeInViewportAsync(new() { Ratio = 1 });

        await Page.Mouse.WheelAsync(0, -5000);
        await Expect(bottomBar).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    /// <summary>
    /// The license notice is a page of the site, which the app's About page links (bitfabric-internal/specs/home-page.md,
    /// 2026-11-19), with its title under the bar.
    /// </summary>
    [TestMethod]
    public async Task TheLicensesPage_Should_ShowItsTitleUnderTheBar_AndLinkEachLibrary()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.Address, LandingRoutes.OpenSourceLicenses).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(LandingShellPage.PageHeading(Page)).ToHaveTextAsync(LandingStrings.OpenSourceLicensesTitle);
        await Expect(Page.Locator(".dep-name").First).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task TheSitesHeader_Should_StandOutsideTheMainContent_AndHaveALinkThatSkipsIt()
    {
        await using var server = new LandingTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.Address, $"en-US{LandingRoutes.Trust}").ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.Locator("main")).ToHaveCountAsync(1);
        await Expect(Page.Locator("main h1")).ToHaveCountAsync(1);
        await Expect(Page.Locator("main .top-bar, main .bottom-bar")).ToHaveCountAsync(0);

        var address = Page.Url;
        var skip = Page.Locator("a[href$='#main']");
        Assert.IsTrue(await skip.EvaluateAsync<bool>("link => { const all = [...document.querySelectorAll('a[href], button')]; return all[0] === link; }"), "It is the first the Tab key reaches.");
        await Expect(skip).Not.ToBeInViewportAsync();

        await skip.FocusAsync();
        await Expect(skip).ToBeInViewportAsync();
        await skip.PressAsync("Enter");

        await Expect(Page).ToHaveURLAsync($"{address}#main");
        await Expect(Page.Locator("main")).ToBeFocusedAsync();
        await Page.Keyboard.PressAsync("Tab");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => document.querySelector('main').contains(document.activeElement)"), "The next Tab goes on in the content.");

        // The bar still stays at the top as the page scrolls, and a phone's bottom bar still leaves with the scroll
        await Page.SetViewportSizeAsync(412, 915);
        await Expect(LandingShellPage.BottomBar(Page)).ToBeInViewportAsync();
        await Page.EvaluateAsync("() => document.querySelector('.bit-ash-main').scrollTo({ top: 1500, behavior: 'instant' })");
        await Expect(LandingShellPage.BottomBar(Page)).Not.ToBeInViewportAsync();
        await Expect(LandingShellPage.TopBar(Page)).ToBeInViewportAsync();
    }

    /// <summary>
    /// The home page's one h1 is its hero's title, so the header, which names every other page in its h1, has no heading
    /// there (bitfabric-internal/specs/home-page.md, 2026-11-18).
    /// </summary>
    private async Task ExpectTheHomePagesHeading()
    {
        await Expect(LandingShellPage.PageHeading(Page)).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = LandingStrings.AppHomeBuildWithAIOwnEverything })).ToBeVisibleAsync();
    }

    /// <summary>The About page is one of the home page's siblings, with its own title as its one h1 (bitfabric-internal/specs/home-page.md, 2026-11-19).</summary>
    private async Task ExpectTheAboutPagesHeading()
    {
        await Expect(LandingShellPage.PageHeading(Page)).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = LandingStrings.AboutTitle })).ToBeVisibleAsync();
    }
}
