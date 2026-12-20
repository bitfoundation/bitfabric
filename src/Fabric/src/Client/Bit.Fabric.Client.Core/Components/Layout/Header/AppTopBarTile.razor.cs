// [mirror] an entry of the top bar's menus - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Components/Layout/Header/LandingTopBarTile.razor.cs
namespace Bit.Fabric.Client.Core.Components.Layout.Header;

/// <summary>
/// One entry of the top bar's menus (AppTopBar): its icon or monogram, its name and, under it, the line the app says about
/// the page, or for a section on a phone what the section gives.
/// </summary>
public partial class AppTopBarTile
{
    [Parameter, EditorRequired] public string Text { get; set; } = default!;

    [Parameter] public string? Line { get; set; }

    [Parameter] public string? IconName { get; set; }

    [Parameter] public string? Monogram { get; set; }

    /// <summary>The page it opens; without one it calls <see cref="OnClick"/>, as a section on a phone does.</summary>
    [Parameter] public string? Href { get; set; }

    /// <summary>Opens <see cref="Href"/> in a tab of its own.</summary>
    [Parameter] public bool NewTab { get; set; }

    [Parameter] public EventCallback OnClick { get; set; }

    /// <summary>Marks it as the page shown.</summary>
    [Parameter] public bool Current { get; set; }

    /// <summary>Draws it as a card, with room for a thumb: a phone's menu.</summary>
    [Parameter] public bool Card { get; set; }
}
