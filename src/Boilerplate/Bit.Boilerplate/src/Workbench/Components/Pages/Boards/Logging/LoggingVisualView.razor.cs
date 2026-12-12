namespace Boilerplate.Workbench.Components.Pages.Boards.Logging;

/// <summary>A visual among the logging, OpenTelemetry and health checks guide's text (<see cref="LoggingVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class LoggingVisualView
{
    /// <summary>What outside Development is kept of each kind of telemetry, as AppBelemetryProcessor and AppLoggingSampler decide.</summary>
    private static readonly (string What, int Percent, string Kept)[] Rules =
    [
        ("An unexpected error", 100, "always"),
        ("A span slower than a second, unless it's a job", 100, "always"),
        ("A known or transient exception", 5, "5%"),
        ("Warnings, information, other spans", 5, "5%"),
        ("Most metrics, and anything in Development", 100, "all of it")
    ];

    /// <summary>The three answers of a check, and what /health makes of each.</summary>
    private static readonly (string Key, string IconName, string Name, string Code, string When)[] Statuses =
    [
        ("healthy", BitIconName.CompletedSolid, "Healthy", "200", "Everything it checks answers."),
        ("degraded", BitIconName.Warning, "Degraded", "200", "An outside service is down, or a setting that matters is missing: the instance keeps serving."),
        ("unhealthy", BitIconName.ErrorBadge, "Unhealthy", "503", "The database, Hangfire, the disk or an expired certificate: the load balancer takes the instance out.")
    ];

    [Parameter, EditorRequired] public string Kind { get; set; } = default!;
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class LoggingVisuals
{
    /// <summary>The servers and apps, through bit Belemetry, to the exporters the project has.</summary>
    public const string Pipeline = "pipeline";

    /// <summary>What sampling keeps of each kind of telemetry.</summary>
    public const string Sampling = "sampling";

    /// <summary>A check's three answers and the status code /health turns each into.</summary>
    public const string Statuses = "statuses";
}
