// [mirror] app chrome - the top bar's sections, Management among them - keep in sync with:
// - src/Workbench/Components/Chrome/ChromeShell.razor.cs
using Bit.Fabric.Client.Core.Components.Layout.Header;

namespace Bit.Fabric.Client.Core.Components.Layout;

public partial class MainLayout
{
    private AppMenuSection[] menuSections = [];

    [AutoInject] protected IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] protected IAuthorizationService authorizationService = default!;

    private async Task SetMenuItems(ClaimsPrincipal authUser)
    {
        var (manageRoles, manageUsers) = await (authorizationService.IsAuthorized(authUser!, AppFeatures.UserGroupsPage),
            authorizationService.IsAuthorized(authUser!, AppFeatures.Management.Users_View));

        var manageOAuthClients = await authorizationService.IsAuthorized(authUser!, AppFeatures.System.OAuthClients_Manage);

        var manageAppSettings = await authorizationService.IsAuthorized(authUser!, AuthPolicies.APP_SETTINGS_PAGE);

        var viewActivityLog = await authorizationService.IsAuthorized(authUser!, AppFeatures.Management.Audit_View);

        var viewGrowth = await authorizationService.IsAuthorized(authUser!, AppFeatures.System.Growth_View);

        var manageJobs = await authorizationService.IsAuthorized(authUser!, AppFeatures.System.Jobs_Manage);

        var manageAiPrompt = await authorizationService.IsAuthorized(authUser!, AppFeatures.System.SystemPrompts_Write);

        var answerSupportRequests = await authorizationService.IsAuthorized(authUser!, AppFeatures.System.SupportRequests_Manage);

        var manageTenantsGlobally = await authorizationService.IsAuthorized(authUser!, AppFeatures.Management.Tenant_Manage_Global);

        // The bar shows Management only when there is one (See AppMenuSections)
        List<AppMenuLink> management = [];

        if (manageRoles)
        {
            management.Add(Link(localizer[nameof(AppStrings.UserGroups)], BitIconName.WorkforceManagement, PageUrls.Roles));
        }

        if (manageUsers)
        {
            management.Add(Link(localizer[nameof(AppStrings.Users)], BitIconName.SecurityGroup, PageUrls.Users));
        }

        if (manageAppSettings)
        {
            management.Add(Link(localizer[nameof(AppStrings.AppSettingsTitle)], BitIconName.Settings, PageUrls.AppSettings));
        }

        if (viewActivityLog)
        {
            management.Add(Link(localizer[nameof(AppStrings.AuditLogTitle)], BitIconName.FullHistory, PageUrls.ActivityLog));
        }

        if (manageOAuthClients)
        {
            management.Add(Link(localizer[nameof(AppStrings.OAuthClients)], BitIconName.PlugConnected, PageUrls.OAuthClients));
        }

        if (viewGrowth)
        {
            management.Add(Link(localizer[nameof(AppStrings.GrowthTitle)], BitIconName.AreaChart, PageUrls.Growth));
        }

        if (manageJobs)
        {
            management.Add(Link(localizer[nameof(AppStrings.BackgroundJobsTitle)], BitIconName.TaskManager, PageUrls.BackgroundJobs));
        }

        if (manageAiPrompt)
        {
            management.Add(Link(localizer[nameof(AppStrings.SystemPromptsTitle)], BitIconName.TextDocumentSettings, PageUrls.SystemPrompts));
        }

        if (answerSupportRequests)
        {
            management.Add(Link(localizer[nameof(AppStrings.SupportRequestsTitle)], BitIconName.Contact, PageUrls.SupportRequests));
        }

        if (manageTenantsGlobally)
        {
            management.Add(Link(localizer[nameof(AppStrings.ManageAllTenants)], BitIconName.Org, PageUrls.ManageAllTenants));
        }

        // Assigned once complete: a render can happen at any of the awaits above, and AppShell compares the sections by
        // reference (See AppShell.GetParametersRenderKey), so an array filled in after it was assigned would stay half shown.
        menuSections = AppMenuSections.Create(localizer, CultureInfoManager.GetCurrentCultureUrl, AddressesOf, clientCoreSettings.SiteUrl, [.. management]);
    }

    private static AppMenuLink Link(string text, string iconName, string url)
        => new(text, CultureInfoManager.GetCurrentCultureUrl(url), IconName: iconName) { Urls = AddressesOf([url]) };

    /// <summary>
    /// The links lead to the page under the current culture (<c>/en-US/about</c>), the address a full page load serves it
    /// under, so a search engine that follows one meets no redirect. Every page answers to its culture-less url too
    /// (<c>/about</c>), which the app's own code navigates to, and to every other culture's. The top bar marks the page shown
    /// by comparing the address with each link's, so it is given all of those forms.
    /// </summary>
    private static string[] AddressesOf(string[] urls) => [.. urls, .. urls.SelectMany(CultureInfoManager.GetCultureUrls)];
}
