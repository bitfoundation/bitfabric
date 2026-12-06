namespace Boilerplate.Workbench.Components.Pages.Boards.Localization;

/// <summary>A visual among the Localization guide's text (<see cref="LocalizationVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class LocalizationVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class LocalizationVisuals
{
    /// <summary>The same keys in three language files, and what a key one of them lacks shows.</summary>
    public const string Keys = "keys";

    /// <summary>The request culture providers in order, and the one that answers an example request.</summary>
    public const string Providers = "providers";
}
