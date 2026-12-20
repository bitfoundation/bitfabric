// [mirror] the phone's menu - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Components/Layout/Header/LandingTopBarSheet.razor.cs
namespace Bit.Fabric.Client.Core.Components.Layout.Header;

/// <summary>
/// The phone's menu inside the top bar's sheet (AppTopBar): the sections as cards, each saying what it gives the visitor
/// rather than naming its pages (bitfabric-internal/specs/app-shell.md, Horizon); a tap on one shows its pages, and Pricing,
/// one page, opens it. The bar keeps which section is open, so the device's back button can close it.
/// </summary>
public partial class AppTopBarSheet
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [Parameter] public AppMenuSection[] Sections { get; set; } = [];

    /// <summary>The section whose pages are shown, or none for the cards.</summary>
    [Parameter] public AppMenuSection? OpenSection { get; set; }

    [Parameter] public EventCallback<AppMenuSection> OnOpenSection { get; set; }

    [Parameter] public EventCallback OnBack { get; set; }

    /// <summary>Tells whether a page is the one shown, which the bar works out from the address.</summary>
    [Parameter] public Func<AppMenuLink, bool> IsCurrent { get; set; } = _ => false;

    private bool IsCurrentSection(AppMenuSection section) => section.Links.Any(IsCurrent);
}
