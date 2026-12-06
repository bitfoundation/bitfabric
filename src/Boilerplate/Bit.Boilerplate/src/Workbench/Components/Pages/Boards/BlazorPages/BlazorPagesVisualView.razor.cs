namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorPages;

/// <summary>A visual among the Blazor pages guide's text (<see cref="BlazorPagesVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class BlazorPagesVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    /// <summary>The attribute Blazor gives a component's elements, as an example; each component gets its own when it builds.</summary>
    private const string ScopeAttribute = "b-3xk9q2m1fd";
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class BlazorPagesVisuals
{
    /// <summary>The three files of a page and the one component they make.</summary>
    public const string Files = "files";

    /// <summary>Where a page shows: the nav panel on a wide screen, and the bar at the foot of a phone's.</summary>
    public const string Nav = "nav";

    /// <summary>What a scoped selector, a ::deep one and a plain one on a child's class become, and what each reaches.</summary>
    public const string Scope = "scope";

    /// <summary>A token and a fixed color, in the light theme and in the dark one.</summary>
    public const string Theme = "theme";

    /// <summary>The order to style a bit BlazorUI component in, and what never to touch.</summary>
    public const string Ladder = "ladder";
}
