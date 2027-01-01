using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;

namespace Bit.Cli.Telemetry;

/// <summary>
/// What a run sends: never nothing, as a failed run's error report always goes. Turning telemetry off, with
/// <c>bit telemetry off</c>, <c>DO_NOT_TRACK</c> and the rest, is <see cref="Errors"/>.
/// </summary>
public enum TelemetryLevel
{
    /// <summary>Only a failed run's error report, without the options, platforms and tools picked.</summary>
    Errors,

    /// <summary>Everything: the error reports, a share of the runs that went fine, the metrics and what was picked.</summary>
    All
}

public sealed record TelemetryDecision(TelemetryLevel Level, bool Logs, string Reason, bool CanSend)
{
    /// <summary>Whether the run sends more than its error report: the metrics, a share of the runs that went fine and the usage fields.</summary>
    public bool IsActive => Level is TelemetryLevel.All && Reports;

    /// <summary>Whether the run reports at all: a failed run's error report leaves at every level.</summary>
    public bool Reports => CanSend || Logs;

    public bool IsDefault => Reason == DefaultReason;

    public const string DefaultReason = "the default";

    public const string UserReason = "bit telemetry";

    public const string ProjectReason = "this project's setting";

    public const string VsCodeReason = "VS Code's telemetry setting";

    public const string UnreadReason = "a settings file bit can't read";

    public static TelemetryLevel? ParseLevel(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "off" or "false" or "0" or "none" or "no" or "errors" or "error" => TelemetryLevel.Errors,
        "all" or "usage" or "on" or "true" or "1" => TelemetryLevel.All,
        _ => null
    };

    public static string Name(TelemetryLevel level) => level is TelemetryLevel.Errors ? "errors" : "all";

    /// <summary>
    /// What a run sends, from the most specific choice to the least: <c>DO_NOT_TRACK</c>, which turns every tool's telemetry off,
    /// then <c>BIT_CLI_TELEMETRY</c>, then VS Code's setting at off, then the setting of the project <paramref name="folder"/> belongs to (See
    /// <see cref="ProjectSettings"/>), then the user's own (<c>bit telemetry</c>), then the default, all; and
    /// <see cref="MaxVariable"/> caps whichever decides.
    /// </summary>
    /// <param name="canSend">Whether this build has anywhere to send telemetry (See <see cref="BuildInfo.CanSendTelemetry"/>).</param>
    /// <param name="folder">The folder the command works in; null for none, which leaves any project's setting out.</param>
    public static TelemetryDecision Resolve(CliEnvironment environment, CliSettings settings, bool canSend, string? folder = null)
    {
        var decision = Decide(environment, settings, canSend, folder);

        // A tool that runs bit on the user's behalf, such as bit's VS Code extension with VS Code's own telemetry setting, caps what bit sends.
        return LevelIn(environment, MaxVariable) is { } max && max < decision.Level
            ? decision with { Level = max, Reason = MaxVariable }
            : decision;
    }

    /// <summary>The most a run may send, whatever else decides: errors (or off, the same) or all.</summary>
    public const string MaxVariable = "BIT_CLI_TELEMETRY_MAX";

    /// <summary>Whoever sets one of these to a word bit doesn't know, such as <c>disabled</c>, wants less, not the default.</summary>
    private static TelemetryLevel? LevelIn(CliEnvironment environment, string variable) =>
        environment.GetVariable(variable) is { } value && string.IsNullOrWhiteSpace(value) is false ? ParseLevel(value) ?? TelemetryLevel.Errors : null;

    private static TelemetryDecision Decide(CliEnvironment environment, CliSettings settings, bool canSend, string? folder)
    {
        if (environment.IsVariableTrue("DO_NOT_TRACK"))
            return new(TelemetryLevel.Errors, false, "DO_NOT_TRACK", canSend);

        if (environment.GetVariable("BIT_CLI_TELEMETRY") is { } variable)
        {
            if (variable.Trim().Equals("log", StringComparison.OrdinalIgnoreCase))
                return new(TelemetryLevel.All, true, "BIT_CLI_TELEMETRY=log", canSend);

            if (LevelIn(environment, "BIT_CLI_TELEMETRY") is { } fromVariable)
                return new(fromVariable, false, "BIT_CLI_TELEMETRY", canSend);
        }

        // To the customer bit and its extension are one product: VS Code's off is bit's off, in a terminal too.
        if (settings.VsCodeTelemetryOff)
            return new(TelemetryLevel.Errors, false, VsCodeReason, canSend);

        // The file is read first: without one, finding the project is work for nothing.
        var projects = folder is null ? null : ProjectSettings.Load(environment);

        // An off may be in the file that can't be read.
        if (settings.IsUnread || projects is { IsUnread: true })
            return new(TelemetryLevel.Errors, false, UnreadReason, canSend);

        if (folder is not null && projects is { IsEmpty: false } && ProjectKey.Find(folder) is { } project
            && ParseLevel(projects.Telemetry(project)) is { } fromProject)
            return new(fromProject, false, ProjectReason, canSend);

        if (ParseLevel(settings.Telemetry) is { } fromSettings)
            return new(fromSettings, false, UserReason, canSend);

        return new(TelemetryLevel.All, false, DefaultReason, canSend);
    }
}
