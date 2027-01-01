//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// How the app's menu (AppNavMenu) is drawn without the Sales module: the nav panel at the side, a drawer on a phone, with
/// sign in, the current tenant and the app's version in its footer.
/// </summary>
public partial class AppNavPanel
{
    [Parameter, EditorRequired] public AppNavMenu Menu { get; set; } = default!;

    //#if (multitenant == true)
    /// <summary>
    /// The tenant the user is currently signed into, or null when none is selected. Shown next to the app version.
    /// </summary>
    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    /// <summary>Holds the logo of the tenant, a visitor's included.</summary>
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }
    //#endif


    [AutoInject] private IAppUpdateService appUpdateService = default!;
    [AutoInject] private SignInModalService signInModalService = default!;


    private bool isNavPanelOpen;
    private bool isNavPanelToggled;
    private bool itemsAreStale = true;
    private List<BitNavItem> items = [];
    private readonly List<Action> unsubscribers = [];


    private string LogoUrl =>
        //#if (multitenant == true)
        TenantProfile?.GetLogoUrl(AbsoluteServerAddress) ??
        //#endif
        "_content/Boilerplate.Client.Core/images/bit-logo.svg";

    /// <summary>The tenant is cascaded as a class instance, which would re-render the panel and its items on each of MainLayout's renders.</summary>
    protected override object? GetParametersRenderKey()
        => (Menu
            //#if (multitenant == true)
            , CurrentTenant?.Title, CurrentTenant?.Name, TenantProfile?.LogoId
            //#endif
            );

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        Menu.Changed += Menu_Changed;
        NavigationManager.LocationChanged += NavigationManager_LocationChanged;

        unsubscribers.Add(PubSubService.Subscribe(ClientAppMessages.OPEN_NAV_PANEL, async _ =>
        {
            isNavPanelOpen = true;
            isNavPanelToggled = false;
            StateHasChanged();
        }));

        unsubscribers.Add(PubSubService.Subscribe(ClientAppMessages.CLOSE_NAV_PANEL, async _ =>
        {
            isNavPanelOpen = false;
            isNavPanelToggled = false;
            StateHasChanged();
        }));
    }


    /// <summary>Built when the panel renders, once for all the entries that showed up since its last render.</summary>
    private List<BitNavItem> GetItems()
    {
        if (itemsAreStale)
        {
            items = ToNavItems(Menu.GetEntries());
            itemsAreStale = false;
        }

        return items;
    }

    /// <summary>
    /// The items link to the page under the current culture, and are given every other address of it, since BitNav marks
    /// the current page by comparing the address with each item's (See AppNavItem.GetAddresses). A new list each time, as
    /// BitNavPanel tells a change of its items by their list.
    /// </summary>
    private static List<BitNavItem> ToNavItems(IReadOnlyList<AppNavNode> nodes)
    {
        return [.. nodes.Select(node => node.Entry is AppNavItem item
            ? new BitNavItem
            {
                Text = item.Text,
                IconName = item.IconName,
                Url = item.Href,
                AdditionalUrls = item.GetAddresses(),
                Match = item.Match,
                SuffixTemplate = item.ChildContent is { } suffix ? _ => suffix : null
            }
            : new BitNavItem
            {
                Text = node.Entry.Text,
                IconName = node.Entry.IconName,
                ChildItems = ToNavItems(node.Children)
            })];
    }

    private void Menu_Changed()
    {
        itemsAreStale = true;
        StateHasChanged();
    }

    private async Task ModalSignIn()
    {
        await signInModalService.SignIn();
    }

    private async Task UpdateApp()
    {
        await appUpdateService.ForceUpdate();
    }

    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e)
    {
        isNavPanelOpen = false; // The device's back button changes the page, and the drawer would stay over the next one.

        // The sign-in and sign-up buttons href are bound to NavigationManager.GetRelativePath().
        // To ensure the bound values update with each route change, it's necessary to call StateHasChanged on location changes.
        StateHasChanged();
    }


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (disposing is false) return;

        Menu.Changed -= Menu_Changed;
        unsubscribers.ForEach(us => us.Invoke());
        NavigationManager.LocationChanged -= NavigationManager_LocationChanged;

        await base.DisposeAsync(disposing);
    }
}
