//+:cnd:noEmit
// [mirror] app chrome - the menu's items - keep in sync with:
// - src/Client/Boilerplate.Client.Core/Components/Layout/MainLayout.razor
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
//#if (signalR == true)
using Boilerplate.Workbench.Components.Pages.AppPages.Chatbot;
//#endif
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif

namespace Boilerplate.Workbench.Components.Chrome;

/// <summary>
/// The app's chrome around a page in a view: nav panel, header with the account menu, and bottom bar. It follows the
/// view's sign-in state, user and tenant without a server.
/// </summary>
public partial class ChromeShell
{
    /// <summary>As the app's NavBar: the More list's rows take none of the bar's classes.</summary>
    private static readonly IBitComponentParams[] moreListParameters = [new BitNavBarParams { Classes = new() }];

    /// <summary>The view's own address, so the nav items for this page link back to it with its settings.</summary>
    private string currentPageUrl = string.Empty;
    private List<BitNavItem> navPanelItems = [];
    private string? pageSubtitle;
    private Action? unsubscribePageData;

    [AutoInject] private ChromeStore chromeStore = default!;
    [AutoInject] private Boilerplate.Client.Core.ClientCoreSettings settings = default!;
    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private SignInModalService signInModalService = default!;
    [AutoInject] private AuthenticationStateProvider authenticationStateProvider = default!;

    [Parameter] public WorkbenchPageInfo Page { get; set; } = default!;

    [Parameter] public RenderFragment? ChildContent { get; set; }

    //#if (multitenant == true)
    [AutoInject] private WorkbenchTenants tenants = default!;
    [AutoInject] private AbsoluteServerAddressProvider absoluteServerAddress = default!;

    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }
    //#endif

    private string LogoUrl =>
        //#if (multitenant == true)
        TenantProfile?.GetLogoUrl(absoluteServerAddress) ??
        //#endif
        "_content/Boilerplate.Client.Core/images/bit-logo.svg";

    public WorkbenchAuthState Auth => Scenario.Auth;

    public bool IsSignedIn => Auth is not WorkbenchAuthState.SignedOut;

    /// <summary>Whether the app offers its sign-up page, which its menu and nav panel link to then.</summary>
    public bool CanSignUp => settings.FeatureSwitches.SignUp;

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
        unsubscribePageData = pubSubService.Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, payload =>
        {
            (_, pageSubtitle, _) = ((string?, string?, bool))payload!;

            return InvokeAsync(StateHasChanged);
        });

        await SetNavPanelItems();
    }

    /// <summary>Opens the app's own sign-in dialog, as the app's menu and nav panel do to sign in or add an account.</summary>
    public async Task SignIn()
    {
        chromeStore.OpenMenu(false);
        chromeStore.OpenNavPanel(false);

        await signInModalService.SignIn();
    }

    /// <summary>Follows the app's link to one of its pages, which the view opens when the Workbench has it (See PreviewPage).</summary>
    public void GoTo(string pageUrl)
    {
        chromeStore.OpenMenu(false);
        chromeStore.OpenNavPanel(false);

        NavigationManager.NavigateTo(pageUrl);
    }

    // The account actions change the view's scenario instead of calling a server.
    public Task SignOut() => ReportScenario(Scenario with { Auth = WorkbenchAuthState.SignedOut, User = 0 });

    // The view reloads, as what it shows belongs to the account it's signed in as.
    public Task SwitchAccount(WorkbenchDemoUser user) => ReportScenario(Scenario with { User = WorkbenchDemoUsers.All.ToList().IndexOf(user) }, isApplied: false);

    //#if (multitenant == true)
    /// <summary>As the app's menu does: enters the tenant, then the page starts over in it.</summary>
    public void SwitchTenant(Guid tenantId)
    {
        tenants.Enter(tenantId);
        pubSubService.Publish(ClientAppMessages.SOFT_RESTART);
    }

    //#endif

    /// <summary>
    /// The header's menu button opens the nav panel expanded, the way the app's AppNavPanel does on OPEN_NAV_PANEL, so a panel
    /// collapsed on a wide screen doesn't open collapsed on a phone.
    /// </summary>
    public void OpenNavPanel()
    {
        chromeStore.ToggleNavPanel(false);
        chromeStore.OpenNavPanel(true);
    }

    /// <summary>Rebuilds the nav items when the view's scenario changes, since the sign-in state and the user decide them.</summary>
    private void OnScenarioChanged()
    {
        _ = InvokeAsync(async () =>
        {
            await SetNavPanelItems();
            StateHasChanged();
        });
    }

    /// <summary>What a nav item opens: a Workbench page in this view's settings, or the fallback anchor when the Workbench has no such page.</summary>
    public string PageUrl(string pageKey, string fallback)
    {
        if (WorkbenchPageCatalog.Find(pageKey) is null)
            return fallback;

        return pageKey == Page.Key ? currentPageUrl : WorkbenchUrls.Preview(pageKey, Scenario, PaneId);
    }

    /// <summary>Builds the nav panel's items the way the app does, from the signed-in user's permissions, with the showcases added.</summary>
    private async Task SetNavPanelItems()
    {
        var authUser = (await authenticationStateProvider.GetAuthenticationStateAsync()).User;

        List<BitNavItem> items =
        [
            new()
            {
                Text = AppLocalizer[nameof(AppStrings.Home)],
                IconName = BitIconName.Home,
                Url = PageUrl("home", "#home")
            }
        ];

        // The showcases, which the app doesn't have, get a group of their own, without the ones a signed-out visitor can't open.
        items.Add(new()
        {
            Text = Localizer[nameof(WorkbenchStrings.NavShowcases)],
            IconName = BitIconName.Tiles,
            IsExpanded = true,
            ChildItems = [.. WorkbenchPageCatalog.Pages.Where(page => page.HasAppShell && page.CategoryKey != nameof(WorkbenchStrings.CategoryAppPages) && (authUser.IsAuthenticated() || page.NeedsSignIn is false)).Select(page => new BitNavItem
            {
                Text = Localizer[page.TitleKey],
                IconName = page.IconName,
                Url = PageUrl(page.Key, page.Key)
            })]
        });

        //#if (module == "Admin")
        var dashboard = await AuthorizationService.IsAuthorized(authUser, AppFeatures.AdminPanel.Dashboard_View);
        var manageProductCatalog = await AuthorizationService.IsAuthorized(authUser, AppFeatures.AdminPanel.ProductCatalog_View);

        if (dashboard || manageProductCatalog)
        {
            BitNavItem adminPanelItem = new()
            {
                Text = AppLocalizer[nameof(AppStrings.AdminPanel)],
                IconName = BitIconName.Admin,
                ChildItems = []
            };

            items.Add(adminPanelItem);

            if (dashboard)
            {
                adminPanelItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.Dashboard)], IconName = BitIconName.BarChartVerticalFill, Url = PageUrl("dashboard", "#dashboard") });
            }

            if (manageProductCatalog)
            {
                adminPanelItem.ChildItems.AddRange(
                [
                    new() { Text = AppLocalizer[nameof(AppStrings.Categories)], IconName = BitIconName.BuildQueue, Url = PageUrl("categories", "#categories") },
                    new() { Text = AppLocalizer[nameof(AppStrings.Products)], IconName = BitIconName.Product, Url = PageUrl("product-history", "#products") }
                ]);
            }
        }
        //#endif

        //#if (sample == true || offlineDb == true)
        if (await AuthorizationService.IsAuthorized(authUser, AppFeatures.Todo.Todo_Manage_Self))
        {
            //#if (offlineDb == true)
            items.Add(new() { Text = AppLocalizer[nameof(AppStrings.OfflineTodoTitle)], IconName = BitIconName.ToDoLogoOutline, Url = PageUrl("offline-todo", "#offline-todo") });
            //#elseif (sample == true)
            items.Add(new() { Text = AppLocalizer[nameof(AppStrings.Todo)], IconName = BitIconName.ToDoLogoOutline, Url = PageUrl("todo", "#todo") });
            //#endif
        }
        //#endif

        items.Add(new() { Text = AppLocalizer[nameof(AppStrings.Terms)], IconName = BitIconName.EntityExtraction, Url = PageUrl("terms", "#terms") });
        items.Add(new() { Text = AppLocalizer[nameof(AppStrings.About)], IconName = BitIconName.Info, Url = "#about" });

        var manageRoles = await AuthorizationService.IsAuthorized(authUser, AppFeatures.UserGroupsPage);
        var manageUsers = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.Users_View);
        var manageOAuthClients = await AuthorizationService.IsAuthorized(authUser, AppFeatures.System.OAuthClients_Manage);
        var manageJobs = await AuthorizationService.IsAuthorized(authUser, AppFeatures.System.Jobs_Manage);
        var viewActivityLog = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.Audit_View);

        //#if (signalR == true)
        var manageAiPrompt = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.SystemPrompts_Write);
        var answerSupportRequests = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.SupportRequests_Manage);
        //#endif

        //#if (multitenant == true)
        var manageTenantsGlobally = await AuthorizationService.IsAuthorized(authUser, AppFeatures.Management.Tenant_Manage_Global);
        //#endif

        if (manageRoles || manageUsers || manageOAuthClients || manageJobs || viewActivityLog
            //#if (signalR == true)
            || manageAiPrompt || answerSupportRequests
            //#endif
            //#if (multitenant == true)
            || manageTenantsGlobally
            //#endif
            )
        {
            BitNavItem managementItem = new()
            {
                Text = AppLocalizer[nameof(AppStrings.Management)],
                IconName = BitIconName.SettingsSecure,
                ChildItems = []
            };

            items.Add(managementItem);

            if (manageRoles)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.UserGroups)], IconName = BitIconName.WorkforceManagement, Url = PageUrl("roles", "#roles") });
            }

            if (manageUsers)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.Users)], IconName = BitIconName.SecurityGroup, Url = PageUrl("users", "#users") });
            }

            if (viewActivityLog)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.AuditLogTitle)], IconName = BitIconName.FullHistory, Url = PageUrl("activity-log", "#activity-log") });
            }

            if (manageOAuthClients)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.OAuthClients)], IconName = BitIconName.PlugConnected, Url = PageUrl("oauth-clients", "#oauth-clients") });
            }

            if (manageJobs)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.BackgroundJobsTitle)], IconName = BitIconName.TaskManager, Url = PageUrl("background-jobs", "#background-jobs") });
            }

            //#if (signalR == true)
            if (manageAiPrompt)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.SystemPromptsTitle)], IconName = BitIconName.TextDocumentSettings, Url = PageUrl("system-prompts", "#system-prompts") });
            }

            if (answerSupportRequests)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.SupportRequestsTitle)], IconName = BitIconName.Contact, Url = PageUrl(SupportRequestsHost.PageKey, "#support-requests") });
            }
            //#endif

            //#if (multitenant == true)
            if (manageTenantsGlobally)
            {
                managementItem.ChildItems.Add(new() { Text = AppLocalizer[nameof(AppStrings.ManageAllTenants)], IconName = BitIconName.Org, Url = PageUrl("all-tenants", "#tenants") });
            }
            //#endif
        }

        if (authUser.IsAuthenticated())
        {
            items.Add(new() { Text = AppLocalizer[nameof(AppStrings.Settings)], IconName = BitIconName.Equalizer, Url = PageUrl("settings", "#settings") });
        }

        // Assigned once complete: the panel tells a change of its items by their list.
        navPanelItems = items;
    }

    public override async ValueTask DisposeAsync()
    {
        ScenarioState.Changed -= OnScenarioChanged;
        unsubscribePageData?.Invoke();

        await base.DisposeAsync();
    }
}
