namespace Boilerplate.Workbench.Components.Pages.Boards.Aspire;

/// <summary>A visual among the .NET Aspire guide's text (<see cref="AspireVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class AspireVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    private static readonly (string Title, string IconName, AspireResource[] Resources)[] Lanes =
    [
        ("Your code, run natively", BitIconName.Code, [.. AspireFacts.Resources.Where(resource => resource.Kind is AspireResourceKind.Project)]),
        ("What it needs", BitIconName.Stack, [.. AspireFacts.Resources.Where(resource => resource.Kind is not AspireResourceKind.Project)])
    ];
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class AspireVisuals
{
    /// <summary>The app host's resources: the project's own code, run natively, beside the containers it needs.</summary>
    public const string Resources = "resources";

    /// <summary>The persistent containers' life, from the first run to the next one after a break.</summary>
    public const string Life = "life";
}
