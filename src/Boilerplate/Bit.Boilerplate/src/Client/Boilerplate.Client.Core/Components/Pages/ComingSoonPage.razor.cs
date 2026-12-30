//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>
/// What the store's pages that are still to come open (AppMainMenu.razor, "Coming soon"): a line that the page is on its way,
/// then what the app already has, each with a link to its page where it has one.
/// </summary>
public partial class ComingSoonPage
{
    private static readonly (string Url, string Title)[] pages =
    [
        (PageUrls.Orders, nameof(AppStrings.NavMenuOrders)),
        (PageUrls.Customers, nameof(AppStrings.NavMenuCustomers)),
        (PageUrls.Payments, nameof(AppStrings.NavMenuPayments)),
        (PageUrls.Discounts, nameof(AppStrings.NavMenuDiscounts)),
        (PageUrls.Reports, nameof(AppStrings.NavMenuReports))
    ];

    private static readonly (string Text, string? Url, string? PageName)[] features =
    [
        (nameof(AppStrings.ComingSoonHasIdentity), $"{PageUrls.Settings}/{PageUrls.SettingsSections.Tfa}", nameof(AppStrings.Settings)),
        (nameof(AppStrings.ComingSoonHasApps), null, null),
        (nameof(AppStrings.ComingSoonHasUserGroups), PageUrls.Roles, nameof(AppStrings.UserGroups)),
        //#if (multitenant == true)
        (nameof(AppStrings.ComingSoonHasTenants), PageUrls.ManageMyTenants, nameof(AppStrings.ManageMyTenants)),
        //#endif
        (nameof(AppStrings.ComingSoonHasAppSettings), PageUrls.AppSettings, nameof(AppStrings.AppSettingsTitle)),
        (nameof(AppStrings.ComingSoonHasActivityLog), PageUrls.ActivityLog, nameof(AppStrings.AuditLogTitle)),
        //#if (signalR == true)
        (nameof(AppStrings.ComingSoonHasAiChat), null, null),
        //#endif
        //#if (notification == true)
        (nameof(AppStrings.ComingSoonHasPush), null, null),
        //#endif
        //#if (offlineDb == true)
        (nameof(AppStrings.ComingSoonHasOffline), PageUrls.OfflineTodo, nameof(AppStrings.OfflineTodoTitle)),
        //#endif
        (nameof(AppStrings.ComingSoonHasLanguages), null, null)
    ];

    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    private string? title;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // One page for each of the addresses, with or without the culture before it (/orders, /en-US/orders).
        var path = new Uri(NavigationManager.Uri).AbsolutePath.TrimEnd('/');
        var page = pages.FirstOrDefault(page => path.EndsWith(page.Url, StringComparison.OrdinalIgnoreCase));
        title = page.Title is null ? null : Localizer[page.Title];
    }
}
