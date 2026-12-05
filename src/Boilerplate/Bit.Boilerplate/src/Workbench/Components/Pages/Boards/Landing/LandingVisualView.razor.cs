namespace Boilerplate.Workbench.Components.Pages.Boards.Landing;

/// <summary>A visual among the Landing Page guide's text (<see cref="LandingVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class LandingVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class LandingVisuals
{
    /// <summary>The landing page's two projects, what each holds, and the app's projects it doesn't reference.</summary>
    public const string Map = "map";

    /// <summary>The nine samples: path, business, launch state, pages and chat.</summary>
    public const string Samples = "samples";

    /// <summary>The three launch states, what sets each, and what the page shows in it.</summary>
    public const string Launch = "launch";
}
