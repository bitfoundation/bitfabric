//+:cnd:noEmit
namespace Boilerplate.WorkbenchTests.Features.Chrome;

/// <summary>The app's side menu in a view: what it offers each user and a signed-out visitor, moving between pages from it with the shell following, and its footer.</summary>
[TestClass, TestCategory("UITest")]
public class SideMenuUITests : AppViewPageTest
{
    private const string Wide = "?device=desktop-1536";

    private ILocator Search => SideMenu.GetByRole(AriaRole.Searchbox);

    private ILocator Overlay => View().Locator(".bit-npn-ovl");

    /// <summary>The page the shell has selected in its list of pages, which a phone folds away under the header's first button.</summary>
    private ILocator CurrentPageInTheShell => Page.GetByRole(AriaRole.Navigation, new() { Name = WorkbenchStrings.Pages, Exact = true }).Locator("[aria-current='page']");

    /// <summary>The open page's title in the header, which every surface shows.</summary>
    private ILocator TitleInTheHeader => Page.Locator("header.shell-header .crumb-title");

    // A swipe takes a finger, and a desktop's view has a mouse.
    [TestMethod, Surfaces(WorkbenchSurface.PhoneWithAgent)]
    public async Task ASwipe_Should_CloseTheDrawer(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme");

        await OpenSideMenu();

        var drawer = await WorkbenchTestReviewer.WaitFor(async () => (await SideMenu.BoundingBoxAsync())!, box => box.X >= 0);

        await SwipeWithAFinger((drawer.Width - 10, 300), (10, 300));

        await Expect(Search).Not.ToBeInViewportAsync();
    }

    [TestMethod]
    public async Task ASignedOutVisitor_Should_BeOfferedOnlyThePagesTheyCanOpen()
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await OpenSideMenu();

        await Expect(SideMenuLink(WorkbenchStrings.ThemePageTitle)).ToBeVisibleAsync();

        foreach (var title in new[] { AppStrings.Home, AppStrings.Terms, AppStrings.About })
        {
            await Expect(SideMenuLink(title)).ToBeVisibleAsync();
        }

        foreach (var title in new[] { WorkbenchStrings.AssistantTitle, AppStrings.Settings })
        {
            await Expect(SideMenuLink(title)).ToHaveCountAsync(0);
        }

        await Expect(SideMenuGroup(AppStrings.Management)).ToHaveCountAsync(0);

        //#if (module == "Admin")
        await Expect(SideMenuGroup(AppStrings.AdminPanel)).ToHaveCountAsync(0);
        //#endif

        //#if (multitenant == true)
        await Expect(SideMenu.Locator(".current-tenant")).ToHaveCountAsync(0);
        //#endif
    }

    [TestMethod]
    public async Task AGlobalAdmin_Should_BeOfferedEverything()
    {
        await OpenWorkbench("theme");

        await OpenSideMenu();

        foreach (var title in new[] { WorkbenchStrings.AssistantTitle, AppStrings.Settings })
        {
            await Expect(SideMenuLink(title)).ToBeVisibleAsync();
        }

        //#if (module == "Admin")
        await Press(SideMenuGroup(AppStrings.AdminPanel));

        foreach (var title in new[] { AppStrings.Dashboard, AppStrings.Categories, AppStrings.Products })
        {
            await Expect(SideMenuLink(title)).ToBeVisibleAsync();
        }
        //#endif

        await Press(SideMenuGroup(AppStrings.Management));

        foreach (var title in new[] { AppStrings.UserGroups, AppStrings.Users, AppStrings.OAuthClients })
        {
            await Expect(SideMenuLink(title)).ToBeVisibleAsync();
        }

        //#if (signalR == true)
        await Expect(SideMenuLink(AppStrings.SystemPromptsTitle)).ToBeVisibleAsync();
        await Expect(SideMenuLink(AppStrings.SupportRequestsTitle)).ToBeVisibleAsync();
        //#endif

        //#if (multitenant == true)
        await Expect(SideMenuLink(AppStrings.ManageAllTenants)).ToBeVisibleAsync();
        //#endif
    }

    //#if (multitenant == true)
    [TestMethod]
    public async Task ATenantAdmin_Should_ManageTheTenantButNotTheSystem()
    {
        await OpenWorkbench("theme", "?user=1");

        await OpenSideMenu();
        await Press(SideMenuGroup(AppStrings.Management));

        foreach (var title in new[] { AppStrings.UserGroups, AppStrings.Users })
        {
            await Expect(SideMenuLink(title)).ToBeVisibleAsync();
        }

        foreach (var title in new[] { AppStrings.OAuthClients, AppStrings.ManageAllTenants })
        {
            await Expect(SideMenuLink(title)).ToHaveCountAsync(0);
        }
    }
    //#endif

    [TestMethod]
    public async Task ADemoUser_Should_NotBeOfferedManagement()
    {
        await OpenWorkbench("theme", "?user=2");

        await OpenSideMenu();

        await Expect(SideMenuLink(AppStrings.Settings)).ToBeVisibleAsync();
        await Expect(SideMenuGroup(AppStrings.Management)).ToHaveCountAsync(0);

        //#if (module == "Admin")
        await Press(SideMenuGroup(AppStrings.AdminPanel));

        await Expect(SideMenuLink(AppStrings.Dashboard)).ToBeVisibleAsync();
        //#endif
    }

    [TestMethod]
    public async Task EveryItem_Should_MoveTheViewToItsPageAndTheShellShouldFollow()
    {
        await OpenWorkbench("theme");

        await OpenSideMenu();
        await Press(SideMenuLink(WorkbenchStrings.AssistantTitle));

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
        await Expect(View().GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.AssistantPromptPlaceholder })).ToBeVisibleAsync();
        await Expect(Search).Not.ToBeInViewportAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));
        await Expect(TitleInTheHeader).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
        await Expect(CurrentPageInTheShell).ToContainTextAsync(WorkbenchStrings.AssistantTitle);

        foreach (var (link, title) in new[]
        {
            (AppStrings.Settings, WorkbenchStrings.SettingsTitle),
            (AppStrings.Home, WorkbenchStrings.AppHomeTitle),
            (WorkbenchStrings.ThemePageTitle, WorkbenchStrings.ThemePageTitle)
        })
        {
            await OpenSideMenu();
            await Press(SideMenuLink(link));

            await Expect(PageTitle).ToHaveTextAsync(title);
            await WaitForViews();
        }

        // Each page is one step in the browser's history.
        await Page.GoBackAsync();
        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AppHomeTitle);
        await Expect(TitleInTheHeader).ToHaveTextAsync(WorkbenchStrings.AppHomeTitle);
        await WaitForViews();

        //#if (module == "Admin")
        await OpenSideMenu();
        await Press(SideMenuGroup(AppStrings.AdminPanel));
        await Press(SideMenuLink(AppStrings.Dashboard));

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AppDashboardTitle);
        await Expect(View().GetByRole(AriaRole.Heading, new() { Name = AppStrings.DashboardRevenueByMonth, Exact = true })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/dashboard"));
        //#endif
    }

    [TestMethod]
    public async Task MovingToAnotherPage_Should_KeepTheViewsSettings()
    {
        await OpenWorkbench("theme", "?theme=dark&auth=signedin&user=1");

        await OpenSideMenu();
        await Press(SideMenuLink(WorkbenchStrings.AssistantTitle));

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));
        await Expect(Page).ToHaveURLAsync(new Regex("theme=dark"));
        await Expect(Page).ToHaveURLAsync(new Regex("auth=signedin"));
        await Expect(Page).ToHaveURLAsync(new Regex("user=1"));
        await WaitForViews();
        await Expect(View().Locator("html")).ToHaveAttributeAsync("bit-theme", new Regex("dark"));
        await Expect(AccountButton(WorkbenchStrings.DemoUserSaleh)).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ALinkToAPageThatIsNotHereOrTheLogo_Should_LeaveTheViewOnItsPage()
    {
        await OpenWorkbench("settings");

        await OpenSideMenu();
        await Press(SideMenuLink(AppStrings.About));

        await Expect(Search).Not.ToBeInViewportAsync();
        await ExpectTheViewStillOn("settings", WorkbenchStrings.SettingsTitle);
        await Expect(View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.FullName, Exact = true })).ToBeVisibleAsync();

        await OpenSideMenu();
        await Press(SideMenu.Locator(".bit-npn-hln"));
        await CloseSideMenu();

        await ExpectTheViewStillOn("settings", WorkbenchStrings.SettingsTitle);
    }

    [TestMethod]
    public async Task TheFootersSignInButtons_Should_OpenTheAppsSignInDialogAndPages()
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await OpenSideMenu();
        await Press(SideMenu.GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }));

        await Expect(SignInDialog).ToBeVisibleAsync();

        foreach (var (name, pageKey) in new[] { (AppStrings.OpenSignInPage, "sign-in"), (AppStrings.SignUp, "sign-up") })
        {
            await OpenWorkbench("theme", "?auth=signedout");

            await OpenSideMenu();
            await Press(SideMenu.GetByRole(AriaRole.Button, new() { Name = name, Exact = true }));

            await ExpectTheViewOn(pageKey);
        }
    }

    [TestMethod]
    public async Task AWideView_Should_ShowTheMenuAsAColumnWithoutItsButtonOrABottomBar()
    {
        await OpenWorkbench("theme", Wide);

        await Expect(SideMenuLink(WorkbenchStrings.ThemePageTitle)).ToBeVisibleAsync();
        await Expect(Header.GetByRole(AriaRole.Button, new() { Name = AppStrings.OpenNavigationMenuTitle, Exact = true })).ToHaveCountAsync(0);
        await Expect(Overlay).ToHaveCountAsync(0);
        await Expect(BottomBar).Not.ToBeVisibleAsync();

        await Press(SideMenuLink(WorkbenchStrings.AssistantTitle));

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));
        await Expect(CurrentPageInTheShell).ToContainTextAsync(WorkbenchStrings.AssistantTitle);
    }

    // A tablet-sized view is wider than a phone's screen.
    [TestMethod]
    public async Task ATabletView_Should_StillReachTheMenu()
    {
        await OpenWorkbench("theme", "?device=ipad-mini");

        var link = SideMenuLink(WorkbenchStrings.AssistantTitle);

        if (await Header.GetByRole(AriaRole.Button, new() { Name = AppStrings.OpenNavigationMenuTitle, Exact = true }).IsVisibleAsync())
        {
            await OpenSideMenu();
        }

        await Expect(link).ToBeInViewportAsync();

        await Press(link);

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
    }
}
