using Bit.Cli.Telemetry;

namespace Bit.Cli.Extension.Components.Parts;

public partial class SettingsPanel
{
    private TelemetryDecision Decision => Project.Telemetry;

    private bool IsOn => Decision.Level is not TelemetryLevel.Off;

    /// <summary>A variable, or VS Code's own setting at off, decides, and the project's setting can't change that.</summary>
    private bool CanChange => State.TelemetryLevel is not "off"
        && Decision.Reason is TelemetryDecision.ProjectReason or TelemetryDecision.UserReason or TelemetryDecision.DefaultReason or TelemetryDecision.MaxVariable;

    private string Note => State.TelemetryLevel is "off"
        ? "Off: VS Code's own telemetry setting is off, so bit sends nothing from here."
        : CanChange is false
            ? $"Off: {Decision.Reason} turns it off on this computer."
            : IsOn
                ? "When something in bit fails, bit tells the people who make it which step failed and why: error codes and versions, never your code, your data, names or paths. Off, nothing is sent from this project, by these pages or by any bit command run in it."
                : "Off: nothing is sent from this project, by these pages or by any bit command run in it.";

    private void Toggle(bool on)
    {
        Project.SetTelemetry(on ? TelemetryLevel.Errors : TelemetryLevel.Off);
        StateHasChanged();
    }
}
