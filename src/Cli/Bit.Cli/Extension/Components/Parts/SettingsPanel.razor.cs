using System.Globalization;
using Bit.BlazorUI;
using Bit.Cli.Telemetry;

namespace Bit.Cli.Extension.Components.Parts;

public partial class SettingsPanel
{
    private const string ConfigureLocale = "workbench.action.configureLocale";
    private const string SelectTheme = "workbench.action.selectTheme";
    private const string OpenSettings = "workbench.action.openSettings";
    private const string AutoSave = "files.autoSave";
    private const string WordWrap = "editor.wordWrap";
    private const string ZoomLevel = "window.zoomLevel";
    private const double MinZoom = -3;
    private const double MaxZoom = 5;

    private static readonly List<BitDropdownItem<string>> Languages = [.. ExtensionLanguage.Supported.Select(language => new BitDropdownItem<string> { Text = language.Name, Value = language.Code })];

    private TelemetryDecision Decision => Project.Telemetry;

    private bool IsOn => Decision.Level is not TelemetryLevel.Off;

    /// <summary>A variable, or VS Code's own setting at off, decides, and the project's setting can't change that.</summary>
    private bool CanChange => State.TelemetryLevel is not "off"
        && Decision.Reason is TelemetryDecision.ProjectReason or TelemetryDecision.UserReason or TelemetryDecision.DefaultReason or TelemetryDecision.MaxVariable;

    private string Note => State.TelemetryLevel is "off"
        ? L["Off: VS Code's own telemetry setting is off, so bit sends nothing from here."]
        : CanChange is false
            ? L["Off: {0} turns it off on this computer.", Decision.Reason]
            : IsOn
                ? L["When something in bit fails, bit tells the people who make it which step failed and why: error codes and versions, never your code, your data, names or paths. Off, nothing is sent from this project, by these pages or by any bit command run in it."]
                : L["Off: nothing is sent from this project, by these pages or by any bit command run in it."];

    /// <summary>VS Code's display language, by its own name, such as Deutsch for de.</summary>
    private string VsCodeLanguage
    {
        get
        {
            try
            {
                var culture = CultureInfo.GetCultureInfo(State.Language);
                return CultureInfo.CurrentUICulture.TextInfo.ToTitleCase(culture.NativeName);
            }
            catch (CultureNotFoundException)
            {
                return State.Language;
            }
        }
    }

    /// <summary>VS Code zooms by a fifth for each level.</summary>
    private string ZoomPercent => (Math.Pow(1.2, State.ZoomLevel)).ToString("P0", CultureInfo.CurrentCulture);

    private Task ZoomAsync(int step) => Actions.ChangeSettingAsync(ZoomLevel, step == 0 ? 0 : Math.Clamp(Math.Round(State.ZoomLevel) + step, MinZoom, MaxZoom));

    private bool IsAutoSaving => State.AutoSave is not "off";

    private bool IsWrapping => State.WordWrap is not "off";

    private Task SetAutoSave(bool on) => Actions.ChangeSettingAsync(AutoSave, on ? "afterDelay" : "off");

    private Task SetWordWrap(bool on) => Actions.ChangeSettingAsync(WordWrap, on ? "on" : "off");

    private void Toggle(bool on)
    {
        Project.SetTelemetry(on ? TelemetryLevel.Errors : TelemetryLevel.Off);
        StateHasChanged();
    }
}
