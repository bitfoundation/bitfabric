namespace Boilerplate.Workbench.Components.Pages.Boards.Mapperly;

/// <summary>A visual among the DTOs and Mapperly guide's text (<see cref="MapperlyVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class MapperlyVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class MapperlyVisuals
{
    /// <summary>An entity's members beside its DTO's: what reaches the client, and what stays on the server.</summary>
    public const string Wire = "wire";

    /// <summary>An update that leaves members out, and what Patch leaves in the row.</summary>
    public const string Patch = "patch";
}
