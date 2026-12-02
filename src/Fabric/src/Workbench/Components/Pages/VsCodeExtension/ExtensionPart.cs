using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// A part of bit's VS Code sidebar: the page's store, and its texts in the view's language. The extension ships its own
/// texts in English and Persian (vscode.l10n bundles), not the Workbench's or the app's, so they are written here in both,
/// beside each other, rather than in WorkbenchStrings.
/// </summary>
public abstract partial class ExtensionPart : WorkbenchComponentBase
{
    [Parameter, EditorRequired] public VsCodeExtensionStore Store { get; set; } = default!;

    protected bool IsPersian => Scenario.Culture?.StartsWith("fa", StringComparison.OrdinalIgnoreCase) is true;

    protected string T(string en, string fa) => IsPersian ? fa : en;

    protected string T(ExtensionText text) => IsPersian ? text.Fa : text.En;

    /// <summary>A count, in Persian digits in Persian. Versions, ports and issue numbers stay as they are written.</summary>
    protected string N(int number)
    {
        var text = number.ToString(CultureInfo.InvariantCulture);

        return IsPersian ? new string([.. text.Select(c => c is >= '0' and <= '9' ? (char)('۰' + (c - '0')) : c)]) : text;
    }

    /// <summary>The chevron of a folded pane or group, pointing the way the text reads, as VS Code's tree does; open, it points down.</summary>
    protected string ExpanderIcon => Scenario.IsRtl ? BitIconName.ChevronLeft : BitIconName.ChevronRight;

    /// <summary>"on", "off" or "forced", from the view's Telemetry switch.</summary>
    protected string Consent => Scenario.GetSwitch(ExtensionSamples.ConsentSwitch) ?? ExtensionSamples.ConsentOn;

    /// <summary>Starred already before this view, as GET /user/starred/{owner}/{repo} would tell.</summary>
    protected bool WasStarred => Scenario.GetSwitch(ExtensionSamples.StarSwitch) is ExtensionSamples.StarStarred;

    /// <summary>Whether the GitHub CLI is signed in to github.com, as bit CLI's setup leaves it.</summary>
    protected bool HasGitHub => Scenario.GetSwitch(ExtensionSamples.StarSwitch) is not ExtensionSamples.StarNoGitHub;

    /// <summary>The cards hidden in this view: the ones the Cards and Stars switches start hidden, and the user's.</summary>
    protected HashSet<string> HiddenCards(ExtensionProject? project) => Store.Hidden([.. Scenario.GetSwitch(ExtensionSamples.CardsSwitch) switch
    {
        ExtensionSamples.CardsSome => ExtensionSamples.SomeHidden,
        ExtensionSamples.CardsAll => [ExtensionSamples.AiToolsCard, .. (project?.Prompts ?? []).Select(prompt => ExtensionSamples.PromptCard(prompt.Key))],
        _ => []
    }, .. Scenario.GetSwitch(ExtensionSamples.StarSwitch) is ExtensionSamples.StarHidden ? [ExtensionSamples.StarCard] : Array.Empty<string>()]);

    protected string Ago(int days) => days switch
    {
        0 => T("today", "امروز"),
        1 => T("yesterday", "دیروز"),
        _ => T($"{days} days ago", $"{N(days)} روز پیش")
    };
}
