namespace Bit.Fabric.WorkbenchTests.Features.Chrome;

/// <summary>The app's top bar in a view: what its sections offer each user and a signed-out visitor, in the bar and in a narrow view's sheet, and moving between pages from them with the shell following.</summary>
[TestClass, TestCategory("UITest")]
public class TopBarUITests : AppViewPageTest
{
    /// <summary>The page the shell has selected in its list of pages, which a phone folds away under the header's first button.</summary>
    private ILocator CurrentPageInTheShell => Page.GetByRole(AriaRole.Navigation, new() { Name = WorkbenchStrings.Pages, Exact = true }).Locator("[aria-current='page']");

    /// <summary>The open page's title in the shell's header, which every surface shows.</summary>
    private ILocator TitleInTheShellsHeader => Page.Locator("header.shell-header .crumb-title");

    private static readonly (string Name, string PageKey)[] managementPages =
    [
        (AppStrings.UserGroups, "roles"),
        (AppStrings.Users, "users"),
        (AppStrings.AppSettingsTitle, "app-settings"),
        (AppStrings.AuditLogTitle, "activity-log"),
        (AppStrings.OAuthClients, "oauth-clients"),
        (AppStrings.GrowthTitle, "growth"),
        (AppStrings.BackgroundJobsTitle, "background-jobs"),
        (AppStrings.SystemPromptsTitle, "system-prompts"),
        (AppStrings.SupportRequestsTitle, "support-requests"),
        (AppStrings.ManageAllTenants, "all-tenants")
    ];

    [TestMethod]
    public async Task ASignedOutVisitor_Should_BeOfferedOnlyThePagesTheyCanOpen()
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await OpenSheet();

        foreach (var name in new[] { AppStrings.AppMenuProduct, AppStrings.Pricing, "Workbench", AppStrings.AppMenuCompany })
        {
            await Expect(SheetCard(name)).ToBeVisibleAsync();
        }

        await Expect(SheetCard(AppStrings.Management)).ToHaveCountAsync(0);

        await Press(SheetCard(WorkbenchStrings.NavShowcases));

        await Expect(SheetCard(WorkbenchStrings.ThemePageTitle)).ToBeVisibleAsync();
        await Expect(SheetCard(WorkbenchStrings.AssistantTitle)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task ATenantAdmin_Should_ManageTheTenantButNotTheSystem()
    {
        await OpenWorkbench("theme", "?user=1");

        await OpenSheet(AppStrings.Management);

        foreach (var name in new[] { AppStrings.UserGroups, AppStrings.Users })
        {
            await Expect(SheetCard(name)).ToBeVisibleAsync();
        }

        foreach (var name in new[] { AppStrings.OAuthClients, AppStrings.GrowthTitle, AppStrings.BackgroundJobsTitle, AppStrings.SystemPromptsTitle, AppStrings.SupportRequestsTitle, AppStrings.ManageAllTenants })
        {
            await Expect(SheetCard(name)).ToHaveCountAsync(0);
        }
    }

    [TestMethod]
    public async Task ADemoUser_Should_NotBeOfferedManagement()
    {
        await OpenWorkbench("theme", "?user=2");

        await OpenSheet();

        await Expect(SheetCard(WorkbenchStrings.NavShowcases)).ToBeVisibleAsync();
        await Expect(SheetCard(AppStrings.Management)).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task AGlobalAdmin_Should_OpenEveryManagementPageInTheView()
    {
        await OpenWorkbench("theme");

        foreach (var (name, pageKey) in managementPages)
        {
            await OpenSheet(AppStrings.Management);
            await Press(SheetCard(name));

            await ExpectTheViewOn(pageKey);
        }

        // Each page is one step in the browser's history.
        await Page.GoBackAsync();
        await ExpectTheViewOn(managementPages[^2].PageKey);

        await Page.GoBackAsync();
        await ExpectTheViewOn(managementPages[^3].PageKey);
    }

    [TestMethod]
    public async Task AnItem_Should_MoveTheViewToItsPageAndTheShellShouldFollow()
    {
        await OpenWorkbench("theme");

        await OpenSheet(WorkbenchStrings.NavShowcases);
        await Press(SheetCard(WorkbenchStrings.AssistantTitle));

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
        await Expect(View().GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.AssistantPromptPlaceholder })).ToBeVisibleAsync();
        await Expect(Sheet).ToHaveCountAsync(0);
        await ExpectTheViewOn("assistant");
        await Expect(TitleInTheShellsHeader).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
        await Expect(CurrentPageInTheShell).ToContainTextAsync(WorkbenchStrings.AssistantTitle);

        foreach (var (section, name, pageKey) in new[]
        {
            (AppStrings.AppMenuProduct, AppStrings.MonitoringProjects, "projects"),
            (AppStrings.AppMenuCompany, AppStrings.Trust, "app-trust"),
            (AppStrings.AppMenuProduct, AppStrings.Cost, "app-cost")
        })
        {
            await OpenSheet(section);
            await Press(SheetCard(name));

            await ExpectTheViewOn(pageKey);
        }

        await OpenSheet();
        await Press(SheetCard(AppStrings.Pricing));

        await ExpectTheViewOn("app-pricing");
    }

    [TestMethod]
    public async Task MovingToAnotherPage_Should_KeepTheViewsSettings()
    {
        await OpenWorkbench("theme", "?theme=dark&auth=signedin&user=1");

        await OpenSheet(WorkbenchStrings.NavShowcases);
        await Press(SheetCard(WorkbenchStrings.AssistantTitle));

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
    public async Task TheLogoAndGetStarted_Should_OpenTheSitesPagesInTheView()
    {
        await OpenWorkbench("settings");

        await Press(Header.GetByRole(AriaRole.Link, new() { Name = $"bit Fabric, {AppStrings.Home}", Exact = true }));

        await ExpectTheViewOn("app-home");

        await Press(Header.GetByRole(AriaRole.Link, new() { Name = AppStrings.AppHomeGetStarted, Exact = true }));

        await ExpectTheViewOn("new-project");
    }

    [TestMethod]
    public async Task TheSheetsSignIn_Should_OpenTheAppsSignInDialogOverThePage()
    {
        await OpenWorkbench("theme", "?auth=signedout");

        await OpenSheet();
        await Press(View().Locator(".sheet-panel").GetByRole(AriaRole.Button, new() { Name = AppStrings.SignIn, Exact = true }));

        await Expect(SignInDialog).ToBeVisibleAsync();
        await Expect(Sheet).ToHaveCountAsync(0);
        await ExpectTheViewOn("theme");
    }

    [TestMethod]
    public async Task AWideView_Should_ShowTheSectionsInTheBarWithoutTheMenusButtonOrABottomBar()
    {
        await OpenWorkbench("theme", "?device=desktop-1536");

        await Expect(MenuButton).Not.ToBeVisibleAsync();
        await Expect(BottomBar).Not.ToBeVisibleAsync();

        await BarSection(WorkbenchStrings.NavShowcases).HoverAsync();
        await Press(View().Locator(".section-callout").Filter(new() { Visible = true }).GetByRole(AriaRole.Link).Filter(new() { Has = View().GetByText(WorkbenchStrings.AssistantTitle, new() { Exact = true }) }));

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
        await Expect(Page).ToHaveURLAsync(new Regex("/pages/assistant"));
        await Expect(CurrentPageInTheShell).ToContainTextAsync(WorkbenchStrings.AssistantTitle);
    }

    // A tablet-sized view is wider than a phone's screen.
    [TestMethod]
    public async Task ATabletView_Should_StillReachTheMenu()
    {
        await OpenWorkbench("theme", "?device=ipad-mini");

        await OpenSheet(WorkbenchStrings.NavShowcases);
        await Press(SheetCard(WorkbenchStrings.AssistantTitle));

        await Expect(PageTitle).ToHaveTextAsync(WorkbenchStrings.AssistantTitle);
    }
}
