// [mirror] app chrome - the top bar's sections and the management links - keep in sync with:
// - src/Workbench/Components/Chrome/ChromeShell.razor.cs
using Bit.Fabric.Client.Core.Components.Layout.Header;

namespace Bit.Fabric.Client.Core.Components.Layout;

public partial class MainLayout
{
    private AppMenuSection[] menuSections = [];
    private AppMenuLink[] managementLinks = [];

    [AutoInject] protected IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] protected IAuthorizationService authorizationService = default!;

    private async Task SetMenuItems(ClaimsPrincipal authUser)
    {
        var sections = AppMenuSections.Create(localizer, CultureInfoManager.GetCurrentCultureUrl, AddressesOf);

        var tenantIsSelected = await authorizationService.IsAuthorized(authUser!, AuthPolicies.TENANT_SELECTED);

        var (manageRoles, manageUsers) = await (authorizationService.IsAuthorized(authUser!, AppFeatures.Management.Roles_Manage),
            authorizationService.IsAuthorized(authUser!, AppFeatures.Management.Users_Manage));

        var manageOAuthClients = await authorizationService.IsAuthorized(authUser!, AppFeatures.System.OAuthClients_Manage);

        var viewGrowth = await authorizationService.IsAuthorized(authUser!, AppFeatures.System.Growth_View);

        var manageAiPrompt = await authorizationService.IsAuthorized(authUser!, AppFeatures.Management.SystemPrompts_Write);

        if (tenantIsSelected is false)
        {
            manageRoles = manageUsers = false;
            manageAiPrompt = false;
        }

        var manageTenantsGlobally = await authorizationService.IsAuthorized(authUser!, AppFeatures.Management.Tenants_Manage_Global);

        // The account menu lists them under Management, which it shows only when there is one (See AppMenu)
        List<AppMenuLink> management = [];

        if (manageRoles)
        {
            management.Add(Link(localizer[nameof(AppStrings.UserGroups)], BitIconName.WorkforceManagement, PageUrls.Roles));
        }

        if (manageUsers)
        {
            management.Add(Link(localizer[nameof(AppStrings.Users)], BitIconName.SecurityGroup, PageUrls.Users));
        }

        if (manageOAuthClients)
        {
            management.Add(Link(localizer[nameof(AppStrings.OAuthClients)], BitIconName.PlugConnected, PageUrls.OAuthClients));
        }

        if (viewGrowth)
        {
            management.Add(Link(localizer[nameof(AppStrings.GrowthTitle)], BitIconName.AreaChart, PageUrls.Growth));
        }

        if (manageAiPrompt)
        {
            management.Add(Link(localizer[nameof(AppStrings.SystemPromptsTitle)], BitIconName.TextDocumentSettings, PageUrls.SystemPrompts));
        }

        if (manageTenantsGlobally)
        {
            management.Add(Link(localizer[nameof(AppStrings.ManageAllTenants)], BitIconName.Org, PageUrls.ManageAllTenants));
        }

        // Assigned once they are complete: a render can happen at any of the awaits above, and AppShell compares them by
        // reference (See AppShell.GetParametersRenderKey), so arrays filled in after they were assigned would stay half shown.
        menuSections = sections;
        managementLinks = [.. management];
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
