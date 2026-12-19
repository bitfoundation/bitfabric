namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

/// <summary>
/// "How?" under a tile's line: an info toggle that opens a few lines on how it is done, in the tile itself, the way a card's
/// "More info" does (bitfabric-internal/specs/home-page.md, "A card's More info"). The deploy skill's tile has one.
/// </summary>
public partial class AppHomeHow
{
    /// <summary>The part's id, unique on its page.</summary>
    [Parameter, EditorRequired] public string Id { get; set; } = default!;

    [Parameter, EditorRequired] public string Text { get; set; } = default!;

    private bool isOpen;

    private string ToggleId => $"{Id}-toggle";

    private void Toggle(bool open) => isOpen = open;
}
