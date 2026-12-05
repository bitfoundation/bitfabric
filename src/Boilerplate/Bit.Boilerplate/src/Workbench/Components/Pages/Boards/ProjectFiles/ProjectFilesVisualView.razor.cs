namespace Boilerplate.Workbench.Components.Pages.Boards.ProjectFiles;

/// <summary>A visual among the root files guide's text (<see cref="ProjectFilesVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class ProjectFilesVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class ProjectFilesVisuals
{
    /// <summary>Every project of the solution, and which solution file and configuration loads and builds it.</summary>
    public const string Solutions = "solutions";
}
