// [mirror] app chrome - the top bar's sections, Management among them - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/MainLayout.razor.items.cs
using System.Security.Claims;
using Bit.Fabric.Client.Core.Components.Layout.Header;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Audit;
using Bit.Fabric.Workbench.Components.Pages.AppPages.BackgroundJobs;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Chatbot;
using Bit.Fabric.Workbench.Components.Pages.Site;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Workbench.Components.Chrome;

/// <summary>
/// The app's chrome around a page in a view: the app's own top bar (AppTopBar) with the account menu, the page's title and
/// the bottom bar. It follows the view's sign-in state, user and tenant without a server.
/// </summary>
public partial class ChromeShell
{
    /// <summary>The view's own address, so a link to this page leads back to it with its settings.</summary>
    private string currentPageUrl = string.Empty;
    private AppMenuSection[] menuSections = [];
    private string? appPageTitle;
    private string? appPageSubtitle;
    private Action? unsubscribePageData;

    [AutoInject] private ChromeStore chromeStore = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private SignInModalService signInModalService = default!;
    [AutoInject] private AuthenticationStateProvider authenticationStateProvider = default!;

    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    /// <summary>
    /// Whether the page's title is shown under the bar in an h1, as the app's header does only for a page that gives it a
    /// title: bitfabric.co's home page and /features give none, as their own titles are their h1s
    /// (bitfabric-internal/specs/home-page.md, 2026-11-18), and nor do the home page's directions, each of which is a home
    /// page too, or the site's other pages whose heroes hold their h1s the same way, and its not-found page.
    /// </summary>
    private bool ShowsTitle => Page.Key is not (SitePageHost.HomeKey or SitePageHost.FeaturesKey or SitePageHost.CostKey or SitePageHost.CliKey or SitePageHost.FeatureAuditKey
        or SitePageHost.PricingKey or SitePageHost.CompareKey or SitePageHost.ForKey or SitePageHost.TrustKey or SitePageHost.AboutKey
        or SitePageHost.ReleasesKey or SitePageHost.NotFoundKey or SitePageHost.ContentsKey or Pages.HomeDirections.HomeDirectionsPage.Key);

    /// <summary>The title one of the app's pages gives the app's header, in the view's language, or the catalog's for a design.</summary>
    private string Title => Page.AppPageType is not null && appPageTitle is { Length: > 0 } ? appPageTitle : Localizer[Page.TitleKey];

    private string? Subtitle => Page.AppPageType is not null ? appPageSubtitle : null;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    public WorkbenchAuthState Auth => Scenario.Auth;

    public string TenantKey => chromeStore.TenantKey;

    public bool IsSignedIn => Auth is not WorkbenchAuthState.SignedOut;

    /// <summary>The demo user the view is signed in as.</summary>
    public WorkbenchDemoUser ActiveUser => WorkbenchDemoUsers.Find(Scenario.User);

    /// <summary>The other demo users, listed as signed-in accounts when the view shows several accounts.</summary>
    public IEnumerable<WorkbenchDemoUser> OtherAccounts => Auth is WorkbenchAuthState.MultiAccount
        ? WorkbenchDemoUsers.All.Where(u => u != ActiveUser)
        : [];

    protected override async Task OnInitializedAsync()
    {
        currentPageUrl = new Uri(NavigationManager.Uri).PathAndQuery;
        Subscribe(chromeStore);
        ScenarioState.Changed += OnScenarioChanged;
        unsubscribePageData = pubSubService.Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async payload =>
        {
            (appPageTitle, appPageSubtitle, _) = ((string?, string?, bool))payload!;

            await InvokeAsync(StateHasChanged);
        });

        await SetMenuItems();
    }

    /// <summary>Opens the app's own sign-in dialog, as the app's top bar and menu do to sign in or add an account.</summary>
    public async Task SignIn()
    {
        chromeStore.OpenMenu(false);

        await signInModalService.SignIn();
    }

    // The account actions change the view's scenario instead of calling a server.
    public Task SignOut() => ReportScenario(Scenario with { Auth = WorkbenchAuthState.SignedOut, User = 0 });

    // The view reloads, as what it shows belongs to the account it's signed in as.
    public Task SwitchAccount(WorkbenchDemoUser user) => ReportScenario(Scenario with { User = WorkbenchDemoUsers.All.ToList().IndexOf(user) }, isApplied: false);

    public void SwitchTenant(string tenantKey) => chromeStore.SwitchTenant(tenantKey);

    /// <summary>Rebuilds the menus when the view's scenario changes, since the sign-in state and the user decide them.</summary>
    private void OnScenarioChanged()
    {
        _ = InvokeAsync(async () =>
        {
            await SetMenuItems();
            StateHasChanged();
        });
    }

    /// <summary>What a link opens: a Workbench page in this view's settings, or the fallback anchor when the Workbench has no such page.</summary>
    public string PageUrl(string pageKey, string fallback)
    {
        if (WorkbenchPageCatalog.Find(pageKey) is null)
            return fallback;

        return pageKey == Page.Key ? currentPageUrl : WorkbenchUrls.Preview(pageKey, Scenario, PaneId);
    }

    /// <summary>
    /// A design of one of the app's own pages, rather than a showcase: the app's menus list it themselves (Home and Settings)
    /// or reach it from a page (the project wizard, from the home page's Get started), so the Workbench adds no link for it.
    /// </summary>
    public static bool IsAppPage(WorkbenchPageInfo page) =>
        page.CategoryKey is nameof(WorkbenchStrings.CategoryAppPages) or nameof(WorkbenchStrings.CategoryBitFabric);

    /// <summary>The Workbench page that designs one of the app's pages, by the app's address, or an anchor when it has none.</summary>
    private string LinkTo(string pageUrl) => pageUrl switch
    {
        PageUrls.Home => PageUrl(SitePageHost.HomeKey, "#home"),
        PageUrls.Features => PageUrl(SitePageHost.FeaturesKey, "#features"),
        PageUrls.Cost => PageUrl(SitePageHost.CostKey, "#cost"),
        PageUrls.Cli => PageUrl(SitePageHost.CliKey, "#cli"),
        PageUrls.NewProject => PageUrl(SitePageHost.NewProjectKey, "#new"),
        PageUrls.Pricing => PageUrl(SitePageHost.PricingKey, "#pricing"),
        PageUrls.Compare => PageUrl(SitePageHost.CompareKey, "#compare"),
        PageUrls.For => PageUrl(SitePageHost.ForKey, "#for"),
        PageUrls.Trust => PageUrl(SitePageHost.TrustKey, "#trust"),
        PageUrls.Terms => PageUrl(SitePageHost.TermsKey, "#terms"),
        PageUrls.About => PageUrl(SitePageHost.AboutKey, "#about"),
        PageUrls.Projects => PageUrl("projects", "#projects"),
        PageUrls.Settings => PageUrl("settings", "#settings"),
        PageUrls.Growth => PageUrl("growth", "#growth"),
        PageUrls.ActivityLog => PageUrl(ActivityLogHost.PageKey, "#activity-log"),
        PageUrls.BackgroundJobs => PageUrl(BackgroundJobsHost.PageKey, "#background-jobs"),
        PageUrls.Roles => PageUrl("roles", "#roles"),
        PageUrls.Users => PageUrl("users", "#users"),
        PageUrls.OAuthClients => PageUrl("oauth-clients", "#oauth-clients"),
        PageUrls.AppSettings => PageUrl("app-settings", "#app-settings"),
        PageUrls.SystemPrompts => PageUrl("system-prompts", "#system-prompts"),
        PageUrls.SupportRequests => PageUrl(SupportRequestsHost.PageKey, "#support-requests"),
        PageUrls.ManageAllTenants => PageUrl("all-tenants", "#manage-all-tenants"),
        PageUrls.ManageMyTenants => PageUrl("my-tenants", "#manage-my-tenants"),
        PageUrls.Licenses => PageUrl("licenses", "#licenses"),
        PageUrls.Diagnostic => PageUrl("diagnostic", "#diagnostic"),
        _ => $"#{pageUrl.Trim('/').Replace('/', '-')}"
    };

    /// <summary>Builds the bar's sections the way the app does, Management from the signed-in user's permissions, with the showcases added.</summary>
    private async Task SetMenuItems()
    {
        var authUser = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;

        var manageRoles = await AuthorizationService.IsAuthorized(authUser, AppFeatures.UserGroupsPage);
        var manageUsers = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.Users_View);
        var manageOAuthClients = await AuthorizationService.IsAuthorized(authUser, AppFeatures.System.OAuthClients_Manage);
        var manageAppSettings = await AuthorizationService.IsAuthorized(authUser, AuthPolicies.APP_SETTINGS_PAGE);
        var viewActivityLog = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.Audit_View);
        var viewGrowth = await AuthorizationService.IsAuthorized(authUser, AppFeatures.System.Growth_View);
        var manageJobs = await AuthorizationService.IsAuthorized(authUser, AppFeatures.System.Jobs_Manage);

        var manageAiPrompt = await AuthorizationService.IsAuthorized(authUser, AppFeatures.System.SystemPrompts_Write);

        var answerSupportRequests = await AuthorizationService.IsAuthorized(authUser, AppFeatures.System.SupportRequests_Manage);

        var manageTenantsGlobally = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.Tenant_Manage_Global);

        List<AppMenuLink> management = [];

        if (manageRoles)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.UserGroups)], LinkTo(PageUrls.Roles), IconName: BitIconName.WorkforceManagement));
        }

        if (manageUsers)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.Users)], LinkTo(PageUrls.Users), IconName: BitIconName.SecurityGroup));
        }

        if (manageAppSettings)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.AppSettingsTitle)], LinkTo(PageUrls.AppSettings), IconName: BitIconName.Settings));
        }

        if (viewActivityLog)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.AuditLogTitle)], LinkTo(PageUrls.ActivityLog), IconName: BitIconName.FullHistory));
        }

        if (manageOAuthClients)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.OAuthClients)], LinkTo(PageUrls.OAuthClients), IconName: BitIconName.PlugConnected));
        }

        if (viewGrowth)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.GrowthTitle)], LinkTo(PageUrls.Growth), IconName: BitIconName.AreaChart));
        }

        if (manageJobs)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.BackgroundJobsTitle)], LinkTo(PageUrls.BackgroundJobs), IconName: BitIconName.TaskManager));
        }

        if (manageAiPrompt)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.SystemPromptsTitle)], LinkTo(PageUrls.SystemPrompts), IconName: BitIconName.TextDocumentSettings));
        }

        if (answerSupportRequests)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.SupportRequestsTitle)], LinkTo(PageUrls.SupportRequests), IconName: BitIconName.Contact));
        }

        if (manageTenantsGlobally)
        {
            management.Add(new(AppLocalizer[nameof(AppStrings.ManageAllTenants)], LinkTo(PageUrls.ManageAllTenants), IconName: BitIconName.Org));
        }

        var sections = AppMenuSections.Create(AppLocalizer, LinkTo, urls => [LinkTo(urls[0])], LinkTo, [.. management]);

        // The showcases, which the app doesn't have, get a section of their own at the end, without the ones a signed-out
        // visitor can't open.
        AppMenuLink[] showcases = [.. WorkbenchPageCatalog.Pages
            .Where(page => page.HasAppShell && IsAppPage(page) is false && (authUser.IsAuthenticated() || page.NeedsSignIn is false))
            .Select(page => new AppMenuLink(Localizer[page.TitleKey], PageUrl(page.Key, page.Key), IconName: page.IconName) { Urls = [PageUrl(page.Key, page.Key)] })];

        if (showcases.Length > 0)
        {
            sections = [.. sections, new("showcases", Localizer[nameof(WorkbenchStrings.NavShowcases)], BitIconName.Tiles, Localizer[nameof(WorkbenchStrings.NavShowcasesGives)], showcases)];
        }

        // Assigned once complete, the way MainLayout does it.
        menuSections = sections;
    }

    public override async ValueTask DisposeAsync()
    {
        unsubscribePageData?.Invoke();
        ScenarioState.Changed -= OnScenarioChanged;

        await base.DisposeAsync();
    }
}
