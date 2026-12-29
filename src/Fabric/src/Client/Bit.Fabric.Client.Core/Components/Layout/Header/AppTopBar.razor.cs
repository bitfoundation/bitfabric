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
    /// <summary>The sections' buttons: quiet text, and menus that open as the pointer reaches them.</summary>
    private static readonly IBitComponentParams[] sectionDefaults =
    [
        new BitButtonParams { Variant = BitVariant.Text },
        new BitDropMenuParams { Variant = BitVariant.Text, OpenOnHover = true, Gap = 6, HoverOpenDelay = 80 }
    ];

    private string? openSection;
    private bool isSheetOpen;
    private AppMenuSection? sheetSection;
    private string currentPath = "/";
    private string currentPathAndQuery = "/";

    /// <summary>
    /// Below 960px the sections are hidden until the menu button opens them in the sheet, so there they render right after
    /// the page is first painted.
    /// </summary>
    private bool sectionsDeferred;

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
    }

    private void OpenSheetSection(AppMenuSection section) => sheetSection = section;

    private void SheetBack() => sheetSection = null;

    /// <summary>The device's back button leaves the sheet one level at a time: from a section to the cards, then out of it.</summary>
    private void OnSheetDismissing(BitPanelDismissArgs args)
    {
        if (args.Reason is not BitPanelDismissReason.Back || sheetSection is null)
            return;

        args.Cancel = true;
        SheetBack();
    }

    private async Task SignInFromSheet()
    {
        isSheetOpen = false;
        await OnSignIn.InvokeAsync();
    }

    private void SetCurrentAddress()
    {
        var relative = "/" + NavigationManager.ToBaseRelativePath(NavigationManager.Uri);
        currentPathAndQuery = relative.Split('#')[0];
        var path = currentPathAndQuery.Split('?')[0];
        currentPath = path.Length > 1 ? path.TrimEnd('/') : path;
    }

    /// <summary>Another address closes the menus and the sheet, and marks the section of the page shown.</summary>
    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e)
    {
        SetCurrentAddress();
        openSection = null;
        isSheetOpen = false;

        StateHasChanged();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        NavigationManager.LocationChanged -= NavigationManager_LocationChanged;

        await base.DisposeAsync(disposing);
    }
}
