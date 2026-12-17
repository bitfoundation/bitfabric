namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// The phone's menu inside the top bar's sheet (AppTopBar): the sections as cards, each saying what it gives the user
/// rather than naming its pages; a tap on one shows its pages, and a page of its own opens it. The bar keeps which section
/// is open, so the device's back button can close it.
/// </summary>
public partial class AppTopBarSheet
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [Parameter] public IReadOnlyList<AppTopBarSection> Sections { get; set; } = [];

    /// <summary>The section whose pages are shown, or none for the cards.</summary>
    [Parameter] public AppTopBarSection? OpenSection { get; set; }

    [Parameter] public EventCallback<AppTopBarSection> OnOpenSection { get; set; }

    [Parameter] public EventCallback OnBack { get; set; }

    /// <summary>Tells whether a page is the one shown, which the bar works out from the address.</summary>
    [Parameter] public Func<AppTopBarLink, bool> IsCurrent { get; set; } = _ => false;
}
