namespace Boilerplate.Workbench.Components.Pages.Boards.ErrorHandling;

/// <summary>A visual among the exceptions and error handling guide's text (<see cref="ErrorHandlingVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class ErrorHandlingVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class ErrorHandlingVisuals
{
    /// <summary>What the user reads for a known and an unknown exception, in Production and in Development.</summary>
    public const string Outcomes = "outcomes";

    /// <summary>The exceptions to throw: what derives from RestException with its status, and what from KnownException directly.</summary>
    public const string Family = "family";

    /// <summary>An exception's way from the server's throw to the client's catch.</summary>
    public const string Journey = "journey";

    /// <summary>Where WithData's and WithExtensionData's values land: the logs, the response, the client.</summary>
    public const string Data = "data";

    /// <summary>A message box and a snack bar, as the user sees them.</summary>
    public const string Display = "display";

    /// <summary>The error boundary's page.</summary>
    public const string Boundary = "boundary";

    /// <summary>The exception handlers as a family tree, each with its project and where it runs.</summary>
    public const string Handlers = "handlers";
}
