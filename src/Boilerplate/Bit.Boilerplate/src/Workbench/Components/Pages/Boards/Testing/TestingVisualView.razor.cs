namespace Boilerplate.Workbench.Components.Pages.Boards.Testing;

/// <summary>A visual among the Automated testing guide's text (<see cref="TestingVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class TestingVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class TestingVisuals
{
    /// <summary>The four kinds of test, and which layers of the app each runs for real.</summary>
    public const string Kinds = "kinds";

    /// <summary>A test run, from its first test to its last.</summary>
    public const string Run = "run";

    /// <summary>The hosts a test server starts, and what lives in each.</summary>
    public const string Hosts = "hosts";

    /// <summary>A failing UI test's attempts, and which of them keep a video.</summary>
    public const string Video = "video";

    /// <summary>What a run of every test starts, next to a run of the FastTest category alone.</summary>
    public const string Fast = "fast";
}
