using Bit.Cli.Infrastructure;
using Spectre.Console;

namespace Bit.Cli.Telemetry;

public static class TelemetryNotice
{
    public const int Version = 2;

    public const string DocsUrl = $"{BuildInfo.RepositoryUrl}/tree/main/src/Cli#telemetry";

    public static bool ShouldShow(TelemetryDecision decision, CliSettings settings)
    {
        return decision.IsActive && decision.Logs is false && settings.TelemetryNoticeVersion < Version;
    }

    public static void Show(IAnsiConsole console, CliSettings settings)
    {
        console.WriteLine("Telemetry: bit sends the bit platform team which step failed and why, so failed runs get fixed, and the template options and tools you pick, with a random id for this computer and your project's id; never paths or file contents.");
        console.WriteLine($"Turn off all but the error reports: bit telemetry off. Details: {DocsUrl}");
        console.WriteLine();

        settings.TelemetryNoticeVersion = Version;
        settings.Save();
    }
}
