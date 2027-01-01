using System.Globalization;

namespace Bit.Fabric.Tests.Features.Layout;

/// <summary>
/// The app's main scenarios around its shell - the top bar and its menus, the phone's menu sheet and bottom bar, the
/// page's title, the account menu and the AI chat launcher - as a user goes through them. They describe how the app works
/// today, so a change to the layout or to how it renders (MainLayout, AppShell, AppTopBar, AppMenu, NavBar,
/// AppAiChatPanel) that breaks one of them breaks something users rely on. The site's pages are the landing page's, whose
/// shell mirrors this one (See <see cref="LandingShellUITests"/>).
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public partial class AppShellUITests : AppPageTest
{
    /// <summary>
    /// The app's address alone leads a visitor to the sign-in page, which leads back to the site's home page, on the landing
    /// page (bitfabric-internal/specs/home-page.md).
    /// </summary>
    [TestMethod]
    public async Task AVisitor_Should_StartAtTheSignIn_WithTheWayBackToTheSite()
    {
        await using var server = new AppTestServer(Context);
        await StartWithTheLandingPageAt(server, landingPageUrl);

        await Page.GotoAsync(server.WebAppAddress.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.SignIn}"));
        await Expect(Page).ToHaveTitleAsync(AppStrings.SignInPageTitle);
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = AppStrings.BackToHome })).ToHaveAttributeAsync("href", new Regex($"^{Regex.Escape(landingPageUrl)}"));
    }

    /// <summary>
    /// Around the app's own pages a visitor sees the site's sections, whose pages are the landing page's, one sign in, Get
    /// started and an account menu that belongs to nobody.
    /// </summary>
    [TestMethod]
    public async Task AVisitor_Should_SeeTheAppsShell_WithTheSitesPagesOnTheLandingPage()
    {
        await using var server = new AppTestServer(Context);
        await StartWithTheLandingPageAt(server, landingPageUrl);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = AppStrings.AboutThisAppTitle })).ToBeVisibleAsync();
        // The page's own heading is its one h1
        await Expect(AppShellPage.PageHeading(Page)).ToHaveCountAsync(0);
        await AppShellPage.ExpectAVisitorsShell(Page);
        await AppShellPage.ExpectTheThemesIcons(Page);
        await Expect(AppShellPage.AiChatLauncher(Page)).ToBeVisibleAsync();
        await Expect(AppShellPage.SectionLink(Page, AppStrings.Pricing)).ToHaveAttributeAsync("href", new Regex($"^{Regex.Escape(landingPageUrl)}.*{PageUrls.Pricing}$"));
        await Expect(await AppShellPage.MenuPage(Page, AppStrings.AppMenuCompany, AppStrings.Terms)).ToHaveAttributeAsync("href", new Regex($"^{Regex.Escape(landingPageUrl)}.*{PageUrls.Terms}$"));
    }

    /// <summary>Where the site's pages are, for the app's links to them.</summary>
    private const string landingPageUrl = "https://landing.test/";

    /// <summary>Points the app's links to the site's pages at <paramref name="landing"/>, under Blazor Server and in the browser alike.</summary>
    private async Task StartWithTheLandingPageAt(AppTestServer server, string landing)
    {
        server.BrowserAppConfiguration["LandingPageUrl"] = landing;
        await server.Build(configureTestConfiguration: configuration => configuration["LandingPageUrl"] = landing).Start(TestContext.CancellationToken);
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
        await Expect(Page).ToHaveTitleAsync(AppStrings.About);

        await AppShellPage.SignInPopup(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.Close, Exact = true }).ClickAsync();
        await Expect(AppShellPage.SignInPopup(Page)).ToHaveCountAsync(0);

        await AppShellPage.OpenAccountMenu(Page, AppStrings.AccountMenuTitle);
        await Expect(AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Link, new() { Name = AppStrings.SignIn, Exact = true })).ToHaveCountAsync(0);
        await AppShellPage.AccountMenu(Page).GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }).ClickAsync();

        await Expect(AppShellPage.SignInPopup(Page)).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($"{PageUrls.About}$"));
    }

    /// <summary>A section that opens a menu has the same mark as one that is a page, while a page of its menu is open.</summary>
    [TestMethod]
    public async Task ASection_Should_BeMarked_WhileAPageOfItsMenuIsOpen()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.SetViewportSizeAsync(1366, 800);
        await new TestUser(Guid.Empty, TestData.DefaultTestEmail, TestData.DefaultTestPassword).SignIn(Page, server);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.Projects).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var open = await Background(AppShellPage.Section(Page, AppStrings.AppMenuProduct));
        Assert.AreNotEqual(await Background(AppShellPage.Section(Page, "Workbench")), open);

        static Task<string> Background(ILocator section) => section.EvaluateAsync<string>("section => getComputedStyle(section.parentElement).backgroundColor");
    }

    [TestMethod]
    public async Task ClosingTheMenu_Should_LeaveThePageWhereItIs()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        // Low enough for the page to scroll, whatever it holds
        await Page.SetViewportSizeAsync(320, 480);
        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        await Page.EvaluateAsync("() => { const shell = document.querySelector('.bit-ash-main'); shell.scrollTo({ top: shell.scrollHeight, behavior: 'instant' }); }");
        var before = await ScrollTop();
        Assert.IsGreaterThan(50, before);

        await AppShellPage.OpenSheet(Page);
        Assert.AreEqual("", await AppShellPage.Sheet(Page).EvaluateAsync<string>("sheet => [...sheet.querySelectorAll('.tile-line')].filter(line => line.scrollHeight > line.clientHeight + 1).map(line => line.textContent.trim()).join(', ')"), "These lines end early.");

        await Page.Keyboard.PressAsync("Escape");
        await Expect(AppShellPage.Sheet(Page)).ToHaveCountAsync(0);
        await Page.WaitForTimeoutAsync(500);
        Assert.AreEqual(before, await ScrollTop(), 10);

        Task<double> ScrollTop() => Page.EvaluateAsync<double>("() => document.querySelector('.bit-ash-main').scrollTop");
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
    public async Task SwitchingTheTheme_Should_ApplyAtOnce_AndBeRememberedAfterAReload()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        // The app starts on the device's own color scheme.
        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Dark });

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        var html = Page.Locator("html");
        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("dark"));

        await AppShellPage.OpenAccountMenu(Page, AppStrings.AccountMenuTitle);
        await Expect(AppShellPage.ThemeChoice(Page, AppStrings.SameAsDevice)).ToBeCheckedAsync();
        await AppShellPage.ThemeChoice(Page, AppStrings.Light).ClickAsync();

        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("light"));
        await Expect(AppShellPage.ThemeChoice(Page, AppStrings.Light)).ToBeCheckedAsync();

        await Page.ReloadAsync(new() { WaitUntil = WaitUntilState.NetworkIdle });

        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("light"));
        await Page.WaitForBlazorInteractive();

        // And back to the device's own, whichever it is by then.
        await AppMenuUtils.ClickItem(Page, AppStrings.SameAsDevice, AriaRole.Radio);
        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Page.EmulateMediaAsync(new() { ColorScheme = ColorScheme.Light });
        await Expect(html).ToHaveAttributeAsync("bit-theme", new Regex("light"));
    }

    [TestMethod]
    public async Task SwitchingTheLanguage_Should_TranslateTheApp_AndTurnItRightToLeft()
    {
        await using var server = new AppTestServer(Context);
        await server.Build().Start(TestContext.CancellationToken);

        await Page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.About).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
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
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1, Name = InPersian(nameof(AppStrings.AboutThisAppTitle)) })).ToBeVisibleAsync();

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

        foreach (var title in new[] { AppStrings.UserGroups, AppStrings.Users, AppStrings.AuditLogTitle, AppStrings.OAuthClients, AppStrings.GrowthTitle, AppStrings.SystemPromptsTitle, AppStrings.SupportRequestsTitle, AppStrings.ManageAllTenants })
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
