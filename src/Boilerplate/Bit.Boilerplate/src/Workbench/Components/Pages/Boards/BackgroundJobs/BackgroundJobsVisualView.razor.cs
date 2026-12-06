namespace Boilerplate.Workbench.Components.Pages.Boards.BackgroundJobs;

/// <summary>A visual among the cancellation and background jobs guide's text (<see cref="BackgroundJobsVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class BackgroundJobsVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class BackgroundJobsVisuals
{
    /// <summary>The three ways work the user leaves can end, and when each one fits.</summary>
    public const string Fates = "fates";

    /// <summary>The same work in a request and as a background job: which one the user's leaving cancels.</summary>
    public const string Lifetime = "lifetime";

    /// <summary>The SMS job's runs on a time line, against the two minutes its code lives.</summary>
    public const string Retry = "retry";
}
