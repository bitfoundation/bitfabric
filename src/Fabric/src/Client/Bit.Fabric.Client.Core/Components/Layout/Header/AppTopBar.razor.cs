// [mirror] the top bar - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Components/Layout/Header/LandingTopBar.razor.cs
namespace Bit.Fabric.Client.Core.Components.Layout.Header;

/// <summary>
/// Horizon, the bar at the top of every page but the identity pages (bitfabric-internal/specs/app-shell.md): the logo, the
/// site's sections, whose menus open as the pointer reaches them, then Sign in or Projects, Get started and the account
/// menu. On a phone a button at its start opens the sections in a sheet from the bottom (AppTopBarSheet). It draws only
/// what it is given, so the Workbench's chrome draws the same bar on its own pages.
/// </summary>
public partial class AppTopBar
{
    /// <summary>
    /// The history entry the sheet adds when it opens, and another when a section in it opens, both on the page's own
    /// address, so the device's back button walks back through the sheet the way it came: from a section to the cards, then
    /// out of the sheet.
    /// </summary>
    internal const string SheetState = "app-top-bar-sheet";

    /// <summary>The sections' buttons: quiet text, and menus that open as the pointer reaches them.</summary>
    private static readonly IBitComponentParams[] sectionDefaults =
    [
        new BitButtonParams { Variant = BitVariant.Text },
        new BitDropMenuParams { Variant = BitVariant.Text, OpenOnHover = true, Gap = 6, HoverOpenDelay = 80 }
    ];

    private string? openSection;
    private bool isSheetOpen;
    private AppMenuSection? sheetSection;
    /// <summary>How many history entries the sheet has added: one while it shows the cards, two in a section.</summary>
    private int sheetEntries;
    /// <summary>A page picked in the sheet, opened once the sheet's entries are gone from the history.</summary>
    private string? pendingAddress;
    private string? pendingState;
    /// <summary>Sign in, tapped in the sheet, opens its popup once the sheet's entries are gone, since the popup closes as the address changes.</summary>
    private bool pendingSignIn;
    private IDisposable? locationChangingRegistration;
    private string currentPath = "/";
    private string currentPathAndQuery = "/";

    /// <summary>
    /// Below 960px the sections are hidden until the menu button opens them in the sheet, so there they render right after
    /// the page is first painted.
    /// </summary>
    private bool sectionsDeferred;

    [AutoInject] private History history = default!;

    [Parameter] public AppMenuSection[] Sections { get; set; } = [];

    [Parameter] public bool SignedIn { get; set; }

    [Parameter] public string HomeUrl { get; set; } = "/";

    [Parameter] public string GetStartedUrl { get; set; } = "/";

    /// <summary>Where Projects, which takes Sign in's place once signed in, leads.</summary>
    [Parameter] public string ProjectsUrl { get; set; } = "/";

    [Parameter] public EventCallback OnSignIn { get; set; }

    [Parameter] public RenderFragment? AccountMenu { get; set; }

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        sectionsDeferred = JSRuntime.IsNarrowWindow();
        SetCurrentAddress();
        NavigationManager.LocationChanged += NavigationManager_LocationChanged;
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        if (sectionsDeferred is false) return;

        // A render asked for here would run in the same browser task as the first one, before the browser paints it.
        await Task.Delay(1);
        sectionsDeferred = false;
        StateHasChanged();
    }

    private bool IsCurrent(AppMenuLink link) => link.Urls.Any(url => string.Equals(url, currentPath, StringComparison.OrdinalIgnoreCase) || url == currentPathAndQuery);

    private bool IsCurrent(AppMenuSection section) => section.Links.Any(IsCurrent);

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

    private void OpenSheetSection(AppMenuSection section)
    {
        sheetSection = section;
        sheetEntries = 2;
        NavigationManager.NavigateTo(NavigationManager.Uri, new NavigationOptions { HistoryEntryState = $"{SheetState}/{section.Key}" });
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

    private async Task SignInFromSheet()
    {
        if (sheetEntries is 0)
        {
            await OnSignIn.InvokeAsync();
            return;
        }

        pendingSignIn = true;
        await OnSheetToggled(false);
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

    private void SetCurrentAddress()
    {
        var relative = "/" + NavigationManager.ToBaseRelativePath(NavigationManager.Uri);
        currentPathAndQuery = relative.Split('#')[0];
        var path = currentPathAndQuery.Split('?')[0];
        currentPath = path.Length > 1 ? path.TrimEnd('/') : path;
    }

    /// <summary>
    /// Going back or forth through the sheet's entries shows the level each one stands for; any other address closes the
    /// menus and the sheet, and marks the section of the page shown.
    /// </summary>
    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e)
    {
        SetCurrentAddress();
        openSection = null;

        if (e.HistoryEntryState?.StartsWith(SheetState, StringComparison.Ordinal) is true)
        {
            var key = e.HistoryEntryState.Length > SheetState.Length ? e.HistoryEntryState[(SheetState.Length + 1)..] : null;
            sheetSection = key is null ? null : Sections.FirstOrDefault(section => section.Key == key);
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
                // entry added from here would be numbered after the sheet's, and the next back would go nowhere. The sign in popup,
                // which closes as the address changes, has had this change by then too.
                _ = InvokeAsync(WrapHandled(async () =>
                {
                    await Task.Yield();

                    if (address is not null)
                    {
                        NavigationManager.NavigateTo(address, new NavigationOptions { HistoryEntryState = state });
                    }

                    if (signIn)
                    {
                        await OnSignIn.InvokeAsync();
                    }
                }));
            }
        }

        StateHasChanged();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        NavigationManager.LocationChanged -= NavigationManager_LocationChanged;
        locationChangingRegistration?.Dispose();

        await base.DisposeAsync(disposing);
    }
}
