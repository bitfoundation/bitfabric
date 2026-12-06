namespace Boilerplate.Workbench.Components.Pages.Boards.DevTools;

/// <summary>A visual among the in-app dev tools guide's text (<see cref="DevToolsVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class DevToolsVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class DevToolsVisuals
{
    /// <summary>The ways to open BevTools, all reaching AppDevTools through one message.</summary>
    public const string Doors = "doors";

    /// <summary>Where the app runs, and when BevTools is loaded there.</summary>
    public const string Runs = "runs";

    /// <summary>BevTools' panels, in three groups.</summary>
    public const string Panels = "panels";

    /// <summary>The diagnostic report's sections, from the device and from the server.</summary>
    public const string Report = "report";

    /// <summary>Headers as they arrived beside what the report shows of them.</summary>
    public const string Redactions = "redactions";
}
