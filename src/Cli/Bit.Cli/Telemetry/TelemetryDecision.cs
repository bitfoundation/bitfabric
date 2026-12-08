using Bit.Cli.Infrastructure;
using Bit.Cli.Projects;

namespace Bit.Cli.Telemetry;

public enum TelemetryLevel
{
    Off,
    Errors,
    All
}

public sealed record TelemetryDecision(TelemetryLevel Level, bool LogOnly, string Reason, bool CanSend)
{
    public bool IsActive => Level is not TelemetryLevel.Off && (CanSend || LogOnly);

    public bool IsDefault => Reason == DefaultReason;

    public const string DefaultReason = "the default";

    public const string UserReason = "bit telemetry";

    public const string ProjectReason = "this project's setting";

    public static TelemetryLevel? ParseLevel(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "off" or "false" or "0" or "none" or "no" => TelemetryLevel.Off,
        "errors" or "error" or "on" or "true" or "1" => TelemetryLevel.Errors,
        "all" or "usage" => TelemetryLevel.All,
        _ => null
    };

    public static string Name(TelemetryLevel level) => level switch
    {
        TelemetryLevel.Off => "off",
        TelemetryLevel.Errors => "errors",
        _ => "all"
    };

    /// <summary>
    /// What a run sends, from the most specific choice to the least: the variables that turn every tool's telemetry off (but not
    /// DOTNET_CLI_TELEMETRY_OPTOUT when bit set it for a .NET SDK it installed),
    /// then <c>BIT_CLI_TELEMETRY</c>, then the setting of the project <paramref name="folder"/> belongs to (See
    /// <see cref="ProjectSettings"/>), then the user's own (<c>bit telemetry</c>), then the default, error reports; and
    /// <see cref="MaxVariable"/> caps whichever decides.
    /// </summary>
    /// <param name="canSend">Whether this build has anywhere to send telemetry (See <see cref="BuildInfo.CanSendTelemetry"/>).</param>
    /// <param name="folder">The folder the command works in; null for none, which leaves any project's setting out.</param>
    public static TelemetryDecision Resolve(CliEnvironment environment, CliSettings settings, bool canSend, string? folder = null)
    {
        var decision = Decide(environment, settings, canSend, folder);

        // A tool that runs bit on the user's behalf, such as bit's VS Code extension with VS Code's own telemetry setting, caps what bit sends.
        return ParseLevel(environment.GetVariable(MaxVariable)) is { } max && max < decision.Level
            ? decision with { Level = max, Reason = MaxVariable }
            : decision;
    }

    /// <summary>The most a run may send, whatever else decides: off, errors or all.</summary>
    public const string MaxVariable = "BIT_CLI_TELEMETRY_MAX";

    private static TelemetryDecision Decide(CliEnvironment environment, CliSettings settings, bool canSend, string? folder)
    {
        if (environment.IsVariableTrue("DO_NOT_TRACK"))
            return new(TelemetryLevel.Off, false, "DO_NOT_TRACK", canSend);

        if (environment.IsVariableTrue("DOTNET_CLI_TELEMETRY_OPTOUT") && settings.DotnetTelemetryOptOutByBit is false)
            return new(TelemetryLevel.Off, false, "DOTNET_CLI_TELEMETRY_OPTOUT", canSend);

        if (environment.GetVariable("BIT_CLI_TELEMETRY") is { } variable)
        {
            if (variable.Trim().Equals("log", StringComparison.OrdinalIgnoreCase))
                return new(TelemetryLevel.All, true, "BIT_CLI_TELEMETRY=log", canSend);

            if (ParseLevel(variable) is { } fromVariable)
                return new(fromVariable, false, "BIT_CLI_TELEMETRY", canSend);
        }

        // The file is read first: without one, finding the project is work for nothing.
        if (folder is not null && ProjectSettings.Load(environment) is { IsEmpty: false } projects && ProjectKey.Find(folder) is { } project
            && ParseLevel(projects.Telemetry(project)) is { } fromProject)
            return new(fromProject, false, ProjectReason, canSend);

        if (ParseLevel(settings.Telemetry) is { } fromSettings)
            return new(fromSettings, false, UserReason, canSend);

        return new(TelemetryLevel.Errors, false, DefaultReason, canSend);
    }
}
