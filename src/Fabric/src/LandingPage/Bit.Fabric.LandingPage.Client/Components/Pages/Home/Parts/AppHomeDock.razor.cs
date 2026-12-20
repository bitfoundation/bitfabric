namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

/// <summary>
/// The home page's and /features' "Get started" on the screen's edge. It shows once the page's own button has scrolled away,
/// and hides again at the closing call to action, which has its own (See AppHomePageBase). It is a component of its own so
/// that showing or hiding it renders only the tab: on /features a render of the page is hundreds of components, which a
/// phone running WebAssembly felt on every scroll past the hero or the closing band.
/// </summary>
public partial class AppHomeDock
{
    private bool isShown;

    /// <summary>The button the tab holds.</summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Shows or hides the tab, rendering it only when that changes.</summary>
    public Task SetShown(bool shown) => InvokeAsync(() =>
    {
        if (shown == isShown)
            return;

        isShown = shown;
        StateHasChanged();
    });
}
