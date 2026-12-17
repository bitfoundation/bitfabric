using System.Globalization;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// The app's main scenarios around its shell - the top bar and its menus, the phone's menu sheet and bottom bar, the
/// page's title, the account menu and the AI chat launcher - as a user goes through them. They describe how the app works
/// today, so a change to the layout or to how it renders (MainLayout, AppShell, AppTopBar, AppMenu, NavBar,
/// AppAiChatPanel) that breaks one of them breaks something users rely on.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class AppShellUITests : AppPageTest
{
    [TestMethod]
    public async Task AVisitor_Should_SeeThePublicPartsOfTheApp_AndTheWaysToSignIn()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(Page).ToHaveTitleAsync(AppStrings.HomePageTitle);
        await ExpectTheHomePagesHeading();
        await AppShellPage.ExpectAVisitorsShell(Page);
        await Expect(AppShellPage.AiChatLauncher(Page)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task NavigatingThroughTheApp_Should_KeepTheHeaderInStep_WithThePageShown()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await (await AppShellPage.MenuPage(Page, AppStrings.AppMenuCompany, AppStrings.About)).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
        await Expect(Page).ToHaveTitleAsync(AppStrings.AboutBitFabricPageTitle);
        await ExpectTheAboutPagesHeading();
        // The page picked closes its menu, and its section is marked as the one shown
        await Expect(AppShellPage.SectionMenu(Page)).ToBeHiddenAsync();
        await Expect(AppShellPage.Section(Page, AppStrings.AppMenuCompany)).ToHaveClassAsync(new Regex(@"\bcurrent\b"));
        await Expect(await AppShellPage.MenuPage(Page, AppStrings.AppMenuCompany, AppStrings.About)).ToHaveAttributeAsync("aria-current", "page");

        await AppShellPage.Tile(AppShellPage.SectionMenu(Page), AppStrings.Terms).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Terms}$"));
        await Expect(Page).ToHaveTitleAsync(AppStrings.TermsPageTitle);
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.Terms);
        await Expect(await AppShellPage.MenuPage(Page, AppStrings.AppMenuCompany, AppStrings.Terms)).ToHaveAttributeAsync("aria-current", "page");
        await Expect(AppShellPage.Tile(AppShellPage.SectionMenu(Page), AppStrings.About)).Not.ToHaveAttributeAsync("aria-current", "page");

        // Pricing is a page of its own, right on the bar
        await AppShellPage.SectionLink(Page, AppStrings.Pricing).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Pricing}$"));
        await Expect(AppShellPage.SectionLink(Page, AppStrings.Pricing)).ToHaveAttributeAsync("aria-current", "page");
        await Expect(AppShellPage.Section(Page, AppStrings.AppMenuCompany)).Not.ToHaveClassAsync(new Regex(@"\bcurrent\b"));

        await Page.GoBackAsync();

        // Back again once the terms are on screen, as a user would. Until then Blazor is still asking the router
        // (Brouter's location changing handler) about the first Back, with the browser stepped forward to Pricing, and a
        // Back pressed meanwhile takes that same step again.
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.Terms);
        await Expect(AppShellPage.SectionLink(Page, AppStrings.Pricing)).Not.ToHaveAttributeAsync("aria-current", "page");

        await Page.GoBackAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
        // The header lets go of the terms' title
        await ExpectTheAboutPagesHeading();

        // The page stayed the same document all along: the app navigated in place, it did not reload.
        await Expect(AppShellPage.TopBar(Page)).ToBeVisibleAsync();
        await AppShellPage.ExpectAVisitorsShell(Page);
    }

    /// <summary>
    /// On a phone the bar's sections move into a sheet that rises from the bottom, one level at a time: a card per section
    /// that says what it gives, then the pages of the one tapped (bitfabric-internal/specs/app-shell.md, Horizon), and the
    /// device's back button leaves it one level at a time. The sheet draws nothing before it first opens, and the
    /// acknowledgements, which the About page's last section links, follow the rest of their page.
    /// </summary>
    [TestMethod]
    public async Task OnAPhone_TheMenu_Should_RiseFromTheBottom_AndTakeTheUserToThePagePicked()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(412, 915);
        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(AppShellPage.MainMenu(Page)).ToBeHiddenAsync();
        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);
        var home = Page.Url;

        // The device's back button walks out the way the sheet came: from a section to the cards, then out of the sheet
        await AppShellPage.OpenSheet(Page);
        await AppShellPage.SheetCard(Page, AppStrings.AppMenuCompany).ClickAsync();
        await Expect(AppShellPage.Tile(AppShellPage.Sheet(Page), AppStrings.About)).ToBeVisibleAsync();
        await Page.GoBackAsync();
        await Expect(AppShellPage.SheetCard(Page, AppStrings.AppMenuCompanyGives)).ToBeVisibleAsync();
        await Page.GoBackAsync();
        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(home);

        await AppShellPage.OpenSheet(Page);

        await Expect(AppShellPage.SheetCard(Page, AppStrings.AppMenuCompanyGives)).ToBeVisibleAsync();
        await AppShellPage.SheetCard(Page, AppStrings.AppMenuCompany).ClickAsync();
        await AppShellPage.Tile(AppShellPage.Sheet(Page), AppStrings.About).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
        await ExpectTheAboutPagesHeading();
        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);

        // Back from the page picked returns to the page the sheet opened on, with the sheet closed, and the app shows it
        await Page.GoBackAsync();
        await Expect(Page).ToHaveURLAsync(home);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = AppStrings.AboutTitle })).ToHaveCountAsync(0);
        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Page.GoForwardAsync();
        await ExpectTheAboutPagesHeading();

        // The page shown, picked again, only closes the sheet, which leaves nothing behind in the history
        await AppShellPage.OpenSheet(Page);
        await AppShellPage.SheetCard(Page, AppStrings.AppMenuCompany).ClickAsync();
        await AppShellPage.Tile(AppShellPage.Sheet(Page), AppStrings.About).ClickAsync();
        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
        await Page.GoBackAsync();
        await Expect(Page).ToHaveURLAsync(home);
        await Page.GoForwardAsync();
        await ExpectTheAboutPagesHeading();

        // The license notice is a page of its own, which the About page's last section links
        // (bitfabric-internal/specs/home-page.md, 2026-11-19)
        await Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.AboutLicensesLink }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.OpenSourceLicenses}$"));
        await Expect(AppShellPage.PageHeading(Page)).ToHaveTextAsync(AppStrings.OpenSourceLicensesTitle);
        // Its name goes on with the new tab hint every link that opens a tab has (See AppBitParams)
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Hangfire" }).First).ToBeVisibleAsync();
    }

    /// <summary>
    /// On a phone the bottom bar - Pricing, Features and Trust - is there at the top of a page, and slides away as the
    /// page scrolls down, following the scroll rather than all at once; it comes back as the page returns to its top
    /// (bitfabric-internal/specs/app-shell.md, Horizon).
    /// </summary>
    [TestMethod]
    public async Task OnAPhone_TheBottomBar_Should_LeaveAsThePageScrollsDown_AndComeBackAtTheTop()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(412, 915);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Features).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var bottomBar = AppShellPage.BottomBar(Page);
        foreach (var text in new[] { AppStrings.Pricing, AppStrings.Features, AppStrings.Trust })
        {
            await Expect(bottomBar.GetByRole(AriaRole.Link, new() { Name = text })).ToBeVisibleAsync();
        }
        await Expect(bottomBar).ToBeInViewportAsync(new() { Ratio = 1 });

        await Page.Mouse.MoveAsync(206, 450);

        // A little scroll moves it only part of the way
        await Page.Mouse.WheelAsync(0, 40);
        await Expect(bottomBar).ToBeInViewportAsync();
        await Expect(bottomBar).Not.ToBeInViewportAsync(new() { Ratio = 1 });

        await Page.Mouse.WheelAsync(0, 1200);
        await Expect(bottomBar).Not.ToBeInViewportAsync();
        // The top bar stays
        await Expect(AppShellPage.TopBar(Page)).ToBeInViewportAsync(new() { Ratio = 1 });

        await Page.Mouse.WheelAsync(0, -5000);
        await Expect(bottomBar).ToBeInViewportAsync(new() { Ratio = 1 });
    }

    /// <summary>
    /// The top bar's and the account menu's one sign in opens the popup over the page the visitor is on. The sign in page
    /// stays, for the links and redirects that lead there.
    /// </summary>
    [TestMethod]
    public async Task SignIn_Should_OpenThePopup_AndKeepTheVisitorOnThePage()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await AppShellPage.TopBarButton(Page, AppStrings.SignIn).ClickAsync();

        await Expect(AppShellPage.SignInPopup(Page)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
        await Expect(Page).ToHaveTitleAsync(AppStrings.AboutBitFabricPageTitle);

        await AppShellPage.SignInPopup(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.Close, Exact = true }).ClickAsync();
        await Expect(AppShellPage.SignInPopup(Page)).ToHaveCountAsync(0);

        await AppShellPage.OpenAccountMenu(Page, AppStrings.AccountMenuTitle);
        await Expect(AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Link, new() { Name = AppStrings.SignIn, Exact = true })).ToHaveCountAsync(0);
        await AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }).ClickAsync();

        await Expect(AppShellPage.SignInPopup(Page)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
    }

    /// <summary>
    /// On a phone the sign in at the foot of the menu closes the menu, and its popup stays open over the page: it opens once
    /// the menu's steps are gone from the history, since the popup closes as the address changes.
    /// </summary>
    [TestMethod]
    public async Task OnAPhone_TheMenusSignIn_Should_CloseTheMenu_AndOpenThePopup()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(412, 915);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await AppShellPage.OpenSheet(Page);
        await AppShellPage.SheetFootButton(Page, AppStrings.SignIn).ClickAsync();

        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);
        // The menu is gone once its steps have left the history, and the popup is there after that
        await Expect(AppShellPage.SignInPopup(Page)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
    }

    [TestMethod]
    public async Task TheSignInPage_Should_ReplaceTheAppsLayout_UntilTheUserGoesBackHome()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        // The menus open the popup; the page is where links and redirects lead
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);
        await Expect(AppShellPage.TopBar(Page)).ToHaveCountAsync(0);

        await Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.BackToHome }).ClickAsync();

        await Expect(Page).ToHaveTitleAsync(AppStrings.HomePageTitle);
        await ExpectTheHomePagesHeading();
        await AppShellPage.ExpectAVisitorsShell(Page);
    }

    /// <summary>
    /// The home page's one h1 is its hero's title, so the header, which names every other page in its h1, has no heading
    /// there (bitfabric-internal/specs/home-page.md, 2026-11-18).
    /// </summary>
    private async Task ExpectTheHomePagesHeading(string? title = null)
    {
        await Expect(AppShellPage.PageHeading(Page)).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = title ?? AppStrings.AppHomeBuildWithAIOwnEverything })).ToBeVisibleAsync();
    }

    /// <summary>The About page is one of the home page's siblings, with its own title as its one h1 (bitfabric-internal/specs/home-page.md, 2026-11-19).</summary>
    private async Task ExpectTheAboutPagesHeading()
    {
        await Expect(AppShellPage.PageHeading(Page)).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = AppStrings.AboutTitle })).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task SwitchingTheTheme_Should_ApplyAtOnce_AndBeRememberedAfterAReload()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        // The app starts on the device's own color scheme.
        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var html = Page.Locator("html");
        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        await AppShellPage.OpenAccountMenu(Page, AppStrings.AccountMenuTitle);
        await AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.Dark, Exact = true }).ClickAsync();

        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("light"));
        await Expect(AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.Light, Exact = true })).ToBeVisibleAsync();

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("light"));
    }

    [TestMethod]
    public async Task SwitchingTheLanguage_Should_TranslateTheApp_AndTurnItRightToLeft()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await AppShellPage.OpenAccountMenu(Page, AppStrings.AccountMenuTitle);
        await AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.Language }).ClickAsync();
        await AppShellPage.AccountMenu(Page).GetByText("فارسی", new() { Exact = true }).ClickAsync();

        var persian = CultureInfo.GetCultureInfo("fa-IR");
        string InPersian(string key) => AppStrings.ResourceManager.GetString(key, persian)!;

        var html = Page.Locator("html");
        await Expect(html).ToHaveAttributeAsync("lang", "fa-IR");
        await Expect(html).ToHaveAttributeAsync("dir", "rtl");
        await Expect(AppShellPage.Section(Page, InPersian(nameof(AppStrings.AppMenuCompany)))).ToBeVisibleAsync();
        await ExpectTheHomePagesHeading(InPersian(nameof(AppStrings.AppHomeBuildWithAIOwnEverything)));

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(html).ToHaveAttributeAsync("lang", "fa-IR");
        await Expect(html).ToHaveAttributeAsync("dir", "rtl");
        await Expect(AppShellPage.Section(Page, InPersian(nameof(AppStrings.AppMenuCompany)))).ToBeVisibleAsync();
    }

    /// <summary>
    /// The panel used to write its greeting on its first render, which on a fresh load comes before the user's profile
    /// has arrived, so a signed in user who opened the app was greeted without their name.
    /// </summary>
    [TestMethod]
    public async Task TheAiChatPanel_Should_GreetASignedInUserByName_AfterAReload()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await SignInPanelUtils.SignIn(Page, server, TestData.DefaultTestEmail, TestData.DefaultTestPassword, TestData.DefaultTestFullName);

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await AppShellPage.AiChatLauncher(Page).ClickAsync();

        var panel = Page.GetByRole(AriaRole.Dialog, new() { Name = AppStrings.AiChatPanelTitle });
        await Expect(panel).ToContainTextAsync(string.Format(AppStrings.AiChatPanelInitialResponse, $" {TestData.DefaultTestFullName}"));
    }

    [TestMethod]
    public async Task ASignedInUser_Should_SeeTheirAccountAndWhatTheyManage_AndBeAVisitorAgainAfterSigningOut()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await SignInPanelUtils.SignIn(Page, server, TestData.DefaultTestEmail, TestData.DefaultTestPassword, TestData.DefaultTestFullName);

        // The seeded user manages the app and is signed into a tenant, which the account menu's button shows under their
        // name. Projects takes Sign in's place in the bar.
        await Expect(AppShellPage.CurrentTenant(Page)).ToBeVisibleAsync();
        await Expect(AppShellPage.TopBarLink(Page, AppStrings.MonitoringProjects)).ToBeVisibleAsync();
        await Expect(AppShellPage.TopBarButton(Page, AppStrings.SignIn)).ToHaveCountAsync(0);

        // What they manage is a section of the bar, not of the account menu
        await AppShellPage.OpenAccountMenu(Page, TestData.DefaultTestFullName);
        await Expect(AppShellPage.AccountMenuLink(Page, AppStrings.ProfileTitle)).ToBeVisibleAsync();
        await Expect(AppShellPage.AccountMenuButtonNamed(Page, AppStrings.Management)).ToHaveCountAsync(0);
        await Page.Keyboard.PressAsync("Escape");
        await Expect(AppShellPage.AccountMenu(Page)).ToBeHiddenAsync();

        foreach (var title in new[] { AppStrings.UserGroups, AppStrings.Users, AppStrings.AuditLogTitle, AppStrings.OAuthClients, AppStrings.GrowthTitle, AppStrings.SystemPromptsTitle, AppStrings.ManageAllTenants })
        {
            var tile = await AppShellPage.MenuPage(Page, AppStrings.Management, title);
            await Expect(tile).ToBeVisibleAsync();
            // No line goes under these names, so each sits level with its icon
            await AppShellPage.ExpectTheNameLevelWithItsIcon(tile, title);
        }

        // A page picked there closes the menu and marks the section
        await AppShellPage.Tile(AppShellPage.SectionMenu(Page), AppStrings.Users).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.Users}$"));
        await Expect(AppShellPage.SectionMenu(Page)).ToBeHiddenAsync();
        await Expect(AppShellPage.Section(Page, AppStrings.Management)).ToHaveClassAsync(new Regex(@"\bcurrent\b"));

        await AppShellPage.SignOut(Page, TestData.DefaultTestFullName);

        await AppShellPage.ExpectAVisitorsShell(Page);
        await Expect(AppShellPage.AccountMenuButton(Page, TestData.DefaultTestFullName)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task SigningOut_Should_LeaveNothingOfTheAccountOnTheDevice()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await SignInPanelUtils.SignIn(Page, server, TestData.DefaultTestEmail, TestData.DefaultTestPassword, TestData.DefaultTestFullName);

        await AppShellPage.SignOut(Page, TestData.DefaultTestFullName);
        await AppShellPage.ExpectAVisitorsShell(Page);

        var keptOnTheDevice = await Page.EvaluateAsync<string>("() => JSON.stringify({ ...localStorage }) + JSON.stringify({ ...sessionStorage }) + document.cookie");

        Assert.IsFalse(keptOnTheDevice.Contains(TestData.DefaultTestEmail, StringComparison.OrdinalIgnoreCase), keptOnTheDevice);
        Assert.IsFalse(keptOnTheDevice.Contains(TestData.DefaultTestFullName, StringComparison.OrdinalIgnoreCase), keptOnTheDevice);
    }
}
