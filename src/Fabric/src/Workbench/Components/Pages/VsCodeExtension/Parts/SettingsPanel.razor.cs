using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The project's settings on the sidebar. The telemetry consent is bit CLI's own per-project setting, on by default, the one
/// bit telemetry --project sets: ~/.bitplatform/projects.json, keyed by the project's id or its clone's git folder, so every
/// worktree and clone of it has the same. A variable that turns telemetry off on the computer, like DO_NOT_TRACK, wins and
/// the toggle says so. The hidden cards come back from here.
/// </summary>
public partial class SettingsPanel
{
    /// <summary>"on", "off" or "forced" (off by a variable on this computer), from the scenario's switch.</summary>
    [Parameter, EditorRequired] public string Consent { get; set; } = default!;

    /// <summary>The cards hidden in this view, the switch's and the user's.</summary>
    [Parameter, EditorRequired] public IReadOnlySet<string> Hidden { get; set; } = default!;

    private bool IsForced => Consent is ExtensionSamples.ConsentForced;

    private bool IsConsentOn => IsForced is false && (Store.Consent is "" ? Consent is ExtensionSamples.ConsentOn : Store.Consent is ExtensionSamples.ConsentOn);

    private int HiddenCount => Hidden.Count;

    private void SetConsent(bool isOn) => Store.SetConsent(isOn ? ExtensionSamples.ConsentOn : ExtensionSamples.ConsentOff);
}
