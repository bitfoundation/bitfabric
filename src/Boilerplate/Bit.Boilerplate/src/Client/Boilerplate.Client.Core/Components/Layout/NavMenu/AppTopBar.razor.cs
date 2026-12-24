//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// How the app's menu (AppNavMenu) is drawn with the Sales module: a bar at the top of every page but the identity pages,
/// with the logo, the menu's groups as sections whose menus open as the pointer reaches them, each page in them with its
/// line, and the account menu at its end. On a phone a button at its start opens the sections in a sheet from the bottom
/// (AppTopBarSheet), a card for each.
/// </summary>
public partial class AppTopBar
{
    /// <summary>
    /// The history entry the sheet adds when it opens, and another when a section in it opens, both on the page's own
    /// address, so the device's back button walks back through the sheet the way it came: from a section to the cards, then
    /// out of the sheet.
    /// </summary>
    private const string SheetState = "app-top-bar-sheet";

    /// <summary>The sections' buttons: quiet text, and menus that open as the pointer reaches them.</summary>
    private static readonly IBitComponentParams[] sectionDefaults =
    [
        new BitButtonParams { Variant = BitVariant.Text },
        new BitDropMenuParams { Variant = BitVariant.Text, OpenOnHover = true, Gap = 6, HoverOpenDelay = 80 }
    ];

    [Parameter, EditorRequired] public AppNavMenu Menu { get; set; } = default!;

    //#if (multitenant == true)
    /// <summary>The tenant the user is signed into, shown next to the logo, or null when none is.</summary>
    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    /// <summary>Holds the logo of the tenant, a visitor's included.</summary>
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }
    //#endif


    [AutoInject] private History history = default!;
    [AutoInject] private IAppUpdateService appUpdateService = default!;
    [AutoInject] private SignInModalService signInModalService = default!;


    private bool sectionsAreStale = true;
    private List<AppTopBarSection> sections = [];
    private string? openSection;
    private bool isSheetOpen;
    private AppTopBarSection? sheetSection;
    /// <summary>How many history entries the sheet has added: one while it shows the cards, two in a section.</summary>
    private int sheetEntries;
    /// <summary>A page picked in the sheet, opened once the sheet's entries are gone from the history.</summary>
    private string? pendingAddress;
    private string? pendingState;
    /// <summary>Sign in tapped in the sheet: the dialog opens once the sheet's entries are gone, since a navigation closes it.</summary>
    private bool pendingSignIn;
    private IDisposable? locationChangingRegistration;
    private string currentPath = "/";
    private string? pageTitle;
    private Action? unsubscribePageDataChanged;


    private string LogoUrl =>
        //#if (multitenant == true)
        TenantProfile?.GetLogoUrl(AbsoluteServerAddress) ??
        //#endif
        "_content/Boilerplate.Client.Core/images/bit-logo.svg";

    /// <summary>The tenant is cascaded as a class instance, which would re-render the bar on each of MainLayout's renders.</summary>
    protected override object? GetParametersRenderKey()
        => (Menu
            //#if (multitenant == true)
            , CurrentTenant?.Title, CurrentTenant?.Name, TenantProfile?.LogoId
            //#endif
            );

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        SetCurrentPath();
        Menu.Changed += Menu_Changed;
        NavigationManager.LocationChanged += NavigationManager_LocationChanged;
        unsubscribePageDataChanged = PubSubService.Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async payload =>
        {
            (pageTitle, _, _) = ((string?, string?, bool))payload!;
            StateHasChanged();
        });
    }


    //#if (multitenant == true)
    private string? TenantName => string.IsNullOrWhiteSpace(CurrentTenant?.Title) ? CurrentTenant?.Name : CurrentTenant.Title;
    //#endif

    /// <summary>
    /// Built when the bar renders, once for all the entries that showed up since its last render: a group of the menu is a
    /// section with its pages, and a page outside any group a section of its own.
    /// </summary>
    private List<AppTopBarSection> GetSections()
    {
        if (sectionsAreStale)
        {
            sections = [.. Menu.GetEntries().Select(node => new AppTopBarSection(node.Entry, [.. LinksOf(node)]))];
            sectionsAreStale = false;
        }

        return sections;
    }

    private static IEnumerable<AppTopBarLink> LinksOf(AppNavNode node)
    {
        return node.Entry is AppNavItem item
            ? [new AppTopBarLink(item, item.Href, item.GetAddresses())]
            : node.Children.SelectMany(LinksOf);
    }

    private bool IsCurrent(AppTopBarLink link)
    {
        return link.Item.Match is BitNavMatch.Prefix
            ? link.Addresses.Any(address => currentPath.StartsWith(address, StringComparison.OrdinalIgnoreCase))
            : link.Addresses.Any(address => string.Equals(address, currentPath, StringComparison.OrdinalIgnoreCase));
    }

    private bool IsCurrent(AppTopBarSection section) => section.Links.Any(IsCurrent);

    private void OnSectionToggled(string key, bool open)
    {
        if (open)
        {
            openSection = key;
        }
        else if (openSection == key)
        {
            openSection = null;
        }
    }

    private void OpenSheet()
    {
        isSheetOpen = true;
        sheetSection = null;
        sheetEntries = 1;
        WatchNavigation();
        NavigationManager.NavigateTo(NavigationManager.Uri, new NavigationOptions { HistoryEntryState = SheetState });
    }

    private void OpenSheetSection(AppTopBarSection section)
    {
        sheetSection = section;
        sheetEntries = 2;
        NavigationManager.NavigateTo(NavigationManager.Uri, new NavigationOptions { HistoryEntryState = $"{SheetState}/{section.Key}" });
    }

    private async Task SheetSignIn()
    {
        pendingSignIn = true;
        await history.Go(-sheetEntries);
    }

    private async Task UpdateApp()
    {
        await appUpdateService.ForceUpdate();
    }

    /// <summary>The sheet's own back button does what the device's does.</summary>
    private async Task SheetBack() => await history.Go(-1);

    /// <summary>The sheet dismissed itself (its close button, a tap beside it, a swipe or Escape): its entries leave the history too.</summary>
    private async Task OnSheetToggled(bool isOpen)
    {
        if (isOpen || sheetEntries is 0)
            return;

        isSheetOpen = false;
        await history.Go(-sheetEntries);
    }

    /// <summary>
    /// A page picked while the sheet has entries in the history waits until they are gone, so going back from that page
    /// returns to the page the sheet was opened on rather than into the sheet. The sheet's own steps and the device's back
    /// and forth stay on the page, while a link to the page shown, such as its own card, only closes the sheet.
    /// </summary>
    private async ValueTask OnLocationChanging(LocationChangingContext context)
    {
        if (sheetEntries is 0)
            return;

        var thisPage = IsThisPage(context.TargetLocation);
        if (thisPage && context.IsNavigationIntercepted is false)
            return;

        context.PreventNavigation();
        pendingAddress = thisPage ? null : context.TargetLocation;
        pendingState = context.HistoryEntryState;
        await history.Go(-sheetEntries);
    }

    /// <summary>
    /// Only while the sheet has entries in the history does a navigation wait for OnLocationChanging: a handler slows every
    /// navigation down, and Blazor drops a back that comes while it asks about the one before.
    /// </summary>
    private void WatchNavigation()
    {
        if (sheetEntries > 0)
        {
            locationChangingRegistration ??= NavigationManager.RegisterLocationChangingHandler(OnLocationChanging);
        }
        else
        {
            locationChangingRegistration?.Dispose();
            locationChangingRegistration = null;
        }
    }

    private bool IsThisPage(string address) => string.Equals(NavigationManager.ToAbsoluteUri(address).GetLeftPart(UriPartial.Query),
        new Uri(NavigationManager.Uri).GetLeftPart(UriPartial.Query), StringComparison.OrdinalIgnoreCase);

    private void SetCurrentPath()
    {
        var path = "/" + NavigationManager.ToBaseRelativePath(NavigationManager.Uri).Split('#', '?')[0];
        currentPath = path.Length > 1 ? path.TrimEnd('/') : path;
    }

    private void Menu_Changed()
    {
        sectionsAreStale = true;
        StateHasChanged();
    }

    /// <summary>
    /// Going back or forth through the sheet's entries shows the level each one stands for; any other address closes the
    /// menus and the sheet, and marks the section of the page shown.
    /// </summary>
    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e)
    {
        SetCurrentPath();
        openSection = null;

        if (e.HistoryEntryState?.StartsWith(SheetState, StringComparison.Ordinal) is true)
        {
            var key = e.HistoryEntryState.Length > SheetState.Length ? e.HistoryEntryState[(SheetState.Length + 1)..] : null;
            sheetSection = key is null ? null : GetSections().FirstOrDefault(section => section.Key == key);
            sheetEntries = sheetSection is null ? 1 : 2;
            isSheetOpen = true;
            WatchNavigation();
        }
        else
        {
            sheetSection = null;
            sheetEntries = 0;
            isSheetOpen = false;
            WatchNavigation();

            if (pendingAddress is not null || pendingSignIn)
            {
                var (address, state, signIn) = (pendingAddress, pendingState, pendingSignIn);
                pendingAddress = null;
                pendingSignIn = false;

                // Once Blazor is done with this back: it records where a back landed only after its listeners return, so an
                // entry added from here would be numbered after the sheet's, and the next back would go nowhere. SignInModalService,
                // which closes its dialog on any navigation, has had this one by then too.
                _ = InvokeAsync(WrapHandled(async () =>
                {
                    await Task.Yield();

                    if (address is not null)
                    {
                        NavigationManager.NavigateTo(address, new NavigationOptions { HistoryEntryState = state });
                    }

                    if (signIn)
                    {
                        await signInModalService.SignIn();
                    }
                }));
            }
        }

        StateHasChanged();
    }


    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (disposing is false) return;

        Menu.Changed -= Menu_Changed;
        NavigationManager.LocationChanged -= NavigationManager_LocationChanged;
        locationChangingRegistration?.Dispose();
        unsubscribePageDataChanged?.Invoke();

        await base.DisposeAsync(disposing);
    }
}

/// <summary>A section of the top bar: a group of the menu with its pages, or a page of its own.</summary>
public sealed record AppTopBarSection(AppNavEntry Entry, AppTopBarLink[] Links)
{
    public string Key => Entry.Identity;

    public bool IsPage => Entry is AppNavItem;

    /// <summary>A menu with more pages than one column holds lays them out in two.</summary>
    public bool IsWide => Links.Length > 4;
}

/// <summary>A page of the top bar, with the address it links to and every address that marks it as the page shown.</summary>
public sealed record AppTopBarLink(AppNavItem Item, string Href, string[] Addresses);
