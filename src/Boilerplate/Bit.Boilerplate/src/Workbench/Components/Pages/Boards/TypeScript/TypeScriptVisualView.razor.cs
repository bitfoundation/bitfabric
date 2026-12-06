namespace Boilerplate.Workbench.Components.Pages.Boards.TypeScript;

/// <summary>A visual among the TypeScript guide's text (<see cref="TypeScriptVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class TypeScriptVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class TypeScriptVisuals
{
    /// <summary>What runs before C# compiles: each step's inputs, tool and outputs, then the apps that load the bundle.</summary>
    public const string Pipeline = "pipeline";

    /// <summary>The calls between C# and JavaScript, each with the side it starts from.</summary>
    public const string Bridge = "bridge";
}
