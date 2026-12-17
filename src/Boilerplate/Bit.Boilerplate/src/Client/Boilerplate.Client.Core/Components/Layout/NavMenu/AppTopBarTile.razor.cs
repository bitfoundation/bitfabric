namespace Boilerplate.Client.Core.Components.Layout.NavMenu;

/// <summary>
/// One entry of the top bar's menus (AppTopBar): its icon, its name with what its item adds after it, such as a "Soon"
/// mark, and under it the item's line, or for a section on a phone what the section gives.
/// </summary>
public partial class AppTopBarTile
{
    [Parameter, EditorRequired] public AppNavEntry Item { get; set; } = default!;

    /// <summary>The page it opens; without one it calls <see cref="OnClick"/>, as a section on a phone does.</summary>
    [Parameter] public string? Href { get; set; }

    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>Marks it as the page shown.</summary>
    [Parameter] public bool Current { get; set; }

    /// <summary>Draws it as a card, a phone's menu.</summary>
    [Parameter] public bool Card { get; set; }
}
