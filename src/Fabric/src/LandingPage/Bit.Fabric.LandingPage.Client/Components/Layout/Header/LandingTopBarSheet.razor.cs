// [mirror] the phone's menu - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/Header/AppTopBarSheet.razor.cs
namespace Bit.Fabric.LandingPage.Client.Components.Layout.Header;

/// <summary>
/// The phone's menu inside the top bar's sheet (LandingTopBar): the sections as cards, each saying what it gives the visitor
/// rather than naming its pages (bitfabric-internal/specs/app-shell.md, Horizon); a tap on one shows its pages, and Pricing,
/// one page, opens it. The bar keeps which section is open, so the device's back button can close it.
/// </summary>
public partial class LandingTopBarSheet
{
    [Parameter] public LandingMenuSection[] Sections { get; set; } = [];

    /// <summary>The section whose pages are shown, or none for the cards.</summary>
    [Parameter] public LandingMenuSection? OpenSection { get; set; }

    [Parameter] public EventCallback<LandingMenuSection> OnOpenSection { get; set; }

    [Parameter] public EventCallback OnBack { get; set; }

    /// <summary>Tells whether a page is the one shown, which the bar works out from the address.</summary>
    [Parameter] public Func<LandingMenuLink, bool> IsCurrent { get; set; } = _ => false;

    private bool IsCurrentSection(LandingMenuSection section) => section.Links.Any(IsCurrent);
}
