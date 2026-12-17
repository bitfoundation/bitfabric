//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>
/// What the store's pages that are still to come open (MainLayout.razor, "Coming soon"): the page's name, that eCommerce,
/// marketplace and subscription features are coming, and what the app already gives a store meanwhile.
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

    private static readonly (string IconName, string Text)[] has =
    [
        (BitIconName.Fingerprint, nameof(AppStrings.ComingSoonHasIdentity)),
        (BitIconName.Devices3, nameof(AppStrings.ComingSoonHasApps)),
        //#if (signalR == true)
        (BitIconName.Robot, nameof(AppStrings.ComingSoonHasAiChat)),
        //#endif
        //#if (notification == true)
        (BitIconName.Ringer, nameof(AppStrings.ComingSoonHasPush)),
        //#endif
        //#if (offlineDb == true)
        (BitIconName.Airplane, nameof(AppStrings.ComingSoonHasOffline)),
        //#endif
        (BitIconName.Globe, nameof(AppStrings.ComingSoonHasLanguages)),
        (BitIconName.FullHistory, nameof(AppStrings.ComingSoonHasActivityLog))
    ];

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
