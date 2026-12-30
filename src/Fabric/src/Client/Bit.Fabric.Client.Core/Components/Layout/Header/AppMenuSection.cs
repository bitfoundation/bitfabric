// [mirror] the top bar's sections - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Components/Layout/Header/LandingMenuSection.cs
namespace Bit.Fabric.Client.Core.Components.Layout.Header;

/// <summary>
/// A page in the top bar's menus (AppTopBar): its name, the line the app already says about it, and every address that
/// marks it as the page shown.
/// </summary>
public sealed record AppMenuLink(string Text, string Url, string? Line = null, string? IconName = null)
{
    /// <summary>Every address the page answers to, Url among them (See AppMenuSections.Link).</summary>
    public string[] Urls { get; init; } = [Url];

    /// <summary>A page of another site, such as the Workbench's demo, which opens in a tab of its own.</summary>
    public bool NewTab { get; init; }

    /// <summary>The letters a link with no icon shows instead, such as a product's or an AI agent's name.</summary>
    public string Monogram => string.Concat(Text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(word => char.ToUpperInvariant(word[0])));
}

/// <summary>
/// A section of the top bar: a menu of pages, or one page (Pricing) when <see cref="IsPage"/>, with a line on what it gives
/// the visitor, which a phone's menu shows under its name, and a <see cref="Note"/> its menu opens with, where it has one.
/// </summary>
public sealed record AppMenuSection(string Key, string Text, string IconName, string Gives, AppMenuLink[] Links, bool IsPage = false, string? Note = null)
{
    /// <summary>A menu with more pages than one column holds lays them out in two.</summary>
    public bool IsWide => Links.Length > 4;
}

/// <summary>
/// The site's sections, in the order of the bar (bitfabric-internal/specs/app-shell.md, Horizon), then Management with the
/// management pages the signed in user may open, when there is one. The public pages are the landing page's.
/// </summary>
public static class AppMenuSections
{
    // [mirror] keep in sync with src/LandingPage/Bit.Fabric.LandingPage.Client/Components/Pages/Home/AppHomeNumbers.cs (WorkbenchDemoUrl)
    public const string WorkbenchDemoUrl = "https://workbench.bitfabric.co";

    public const string ProductKey = "product";
    public const string PricingKey = "pricing";
    public const string WorkbenchKey = "workbench";
    public const string CompanyKey = "company";
    public const string ManagementKey = "management";

    public static async Task<AppMenuSection[]> Create(IStringLocalizer<AppStrings> localizer, IAuthorizationService authorizationService, ClientCoreSettings settings, ClaimsPrincipal user)
    {
        AppMenuLink Site(string text, string? line, string? iconName, string url)
            => new(text, settings.SiteUrl(url), line, iconName) { Urls = [] };

        static AppMenuLink Demo(string text, string line, string iconName, string path)
            => new(text, $"{WorkbenchDemoUrl}/{path}", line, iconName) { NewTab = true };

        AppMenuSection[] site =
        [
            new(ProductKey, localizer[nameof(AppStrings.AppMenuProduct)], BitIconName.Puzzle, localizer[nameof(AppStrings.AppMenuProductGives)],
            [
                Site(localizer[nameof(AppStrings.Features)], localizer[nameof(AppStrings.FeaturesTitle)], BitIconName.Puzzle, PageUrls.Features),
                Link(localizer[nameof(AppStrings.MonitoringProjects)], localizer[nameof(AppStrings.MonitoringPitchTitle)], BitIconName.Health, PageUrls.Projects, PageUrls.AddProject, PageUrls.Licenses),
                Site(localizer[nameof(AppStrings.Cost)], localizer[nameof(AppStrings.CostTitle)], BitIconName.Lightbulb, PageUrls.Cost)
            ]),

            new(PricingKey, localizer[nameof(AppStrings.Pricing)], BitIconName.Savings, localizer[nameof(AppStrings.AppMenuPricingGives)],
            [
                Site(localizer[nameof(AppStrings.Pricing)], null, BitIconName.Savings, PageUrls.Pricing)
            ], IsPage: true),

            // The Workbench every project gets, in the template's demo
            new(WorkbenchKey, "Workbench", BitIconName.Devices2, localizer[nameof(AppStrings.AppMenuWorkbenchGives)],
            [
                Demo(localizer[nameof(AppStrings.AppMenuWorkbenchPages)], localizer[nameof(AppStrings.AppMenuWorkbenchPagesLine)], BitIconName.Devices3, "pages"),
                Demo(localizer[nameof(AppStrings.AppMenuWorkbenchProgress)], localizer[nameof(AppStrings.AppMenuWorkbenchProgressLine)], BitIconName.TaskList, "progress"),
                Demo(localizer[nameof(AppStrings.AppMenuWorkbenchBoards)], localizer[nameof(AppStrings.AppMenuWorkbenchBoardsLine)], BitIconName.ViewDashboard, "boards")
            ], Note: localizer[nameof(AppStrings.AppMenuWorkbenchNote)]),

            new(CompanyKey, localizer[nameof(AppStrings.AppMenuCompany)], BitIconName.Info, localizer[nameof(AppStrings.AppMenuCompanyGives)],
            [
                Site(localizer[nameof(AppStrings.Trust)], localizer[nameof(AppStrings.TrustPageTitle)], BitIconName.Shield, PageUrls.Trust),
                Site(localizer[nameof(AppStrings.Terms)], localizer[nameof(AppStrings.AppMenuTermsLine)], BitIconName.EntityExtraction, PageUrls.Terms),
                Site(localizer[nameof(AppStrings.About)], localizer[nameof(AppStrings.AboutTitle)], BitIconName.Info, PageUrls.About)
            ])
        ];

        List<AppMenuLink> management = [];

        foreach (var (policy, text, iconName, url) in new[]
        {
            (AppFeatures.UserGroupsPage, nameof(AppStrings.UserGroups), BitIconName.WorkforceManagement, PageUrls.Roles),
            (AppFeatures.Management.Users_View, nameof(AppStrings.Users), BitIconName.SecurityGroup, PageUrls.Users),
            (AuthPolicies.APP_SETTINGS_PAGE, nameof(AppStrings.AppSettingsTitle), BitIconName.Settings, PageUrls.AppSettings),
            (AppFeatures.Management.Audit_View, nameof(AppStrings.AuditLogTitle), BitIconName.FullHistory, PageUrls.ActivityLog),
            (AppFeatures.System.OAuthClients_Manage, nameof(AppStrings.OAuthClients), BitIconName.PlugConnected, PageUrls.OAuthClients),
            (AppFeatures.System.Growth_View, nameof(AppStrings.GrowthTitle), BitIconName.AreaChart, PageUrls.Growth),
            (AppFeatures.System.Jobs_Manage, nameof(AppStrings.BackgroundJobsTitle), BitIconName.TaskManager, PageUrls.BackgroundJobs),
            (AppFeatures.System.SystemPrompts_Write, nameof(AppStrings.SystemPromptsTitle), BitIconName.TextDocumentSettings, PageUrls.SystemPrompts),
            (AppFeatures.System.SupportRequests_Manage, nameof(AppStrings.SupportRequestsTitle), BitIconName.Contact, PageUrls.SupportRequests),
            (AppFeatures.Management.Tenant_Manage_Global, nameof(AppStrings.ManageAllTenants), BitIconName.Org, PageUrls.ManageAllTenants)
        })
        {
            if (await authorizationService.IsAuthorized(user, policy))
            {
                management.Add(Link(localizer[text], null, iconName, url));
            }
        }

        return management.Count is 0 ? site :
        [
            .. site,
            new(ManagementKey, localizer[nameof(AppStrings.Management)], BitIconName.SettingsSecure, localizer[nameof(AppStrings.AppMenuManagementGives)], [.. management])
        ];
    }

    /// <summary>
    /// The links lead to the page under the current culture (<c>/en-US/about</c>), the address a full page load serves it
    /// under, so a search engine that follows one meets no redirect. Every page answers to its culture-less url too
    /// (<c>/about</c>), which the app's own code navigates to, and to every other culture's. The top bar marks the page shown
    /// by comparing the address with each link's, so it is given all of those forms.
    /// </summary>
    private static AppMenuLink Link(string text, string? line, string iconName, params string[] urls)
        => new(text, CultureInfoManager.GetCurrentCultureUrl(urls[0]), line, iconName) { Urls = [.. urls, .. urls.SelectMany(CultureInfoManager.GetCultureUrls)] };
}
