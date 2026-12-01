using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// What the user changes on bit's VS Code sidebar: the cards they hid with their X, and the ones they brought back; the
/// telemetry consent they set; the stars they gave; the prompts' group, the two searches, the panes they folded, the tab
/// they are on and whether every AI extension shows. The extension keeps the cards, the consent and the stars outside the project folder (bitfabric-internal
/// specs/vscode-extension.md); here they are saved per view, so a reload and a screenshot keep them. It lives in a BlexScope
/// of the page (VsCodeExtensionPage), so it needs no registration at startup.
/// </summary>
[BlexStore(Name = "vscode-extension", Persist = true, Version = 1)]
public partial class VsCodeExtensionStore
{
    [BlexState] private List<string> _dismissed = [];
    [BlexState] private List<string> _restored = [];
    [BlexState] private string _consent = "";
    [BlexState] private bool _isStarred;
    [BlexState] private string _promptGroup = "";
    [BlexState] private string _boardSearch = "";
    [BlexState] private string _workbenchSearch = "";
    [BlexState] private List<string> _closedPanes = [];
    [BlexState] private List<string> _openGroups = [];
    [BlexState] private string _tab = "start";
    [BlexState] private bool _isToolsOpen;

    /// <summary>Hides a card for good, in this project.</summary>
    [BlexAction]
    private void OnDismiss(string key)
    {
        Dismissed = [.. Dismissed.Where(k => k != key), key];
        Restored = [.. Restored.Where(k => k != key)];
    }

    /// <summary>Brings back every card hidden before, the switch's and the user's.</summary>
    [BlexAction]
    private void OnRestore(List<string> hidden)
    {
        Restored = [.. Restored.Union(hidden)];
        Dismissed = [];
    }

    /// <summary>"on" or "off", what the user set on the toggle; empty while they haven't touched it.</summary>
    [BlexAction] private void OnSetConsent(string consent) => Consent = consent;

    [BlexAction] private void OnStar() => IsStarred = true;

    [BlexAction] private void OnSetPromptGroup(string group) => PromptGroup = PromptGroup == group ? "" : group;

    [BlexAction] private void OnSetBoardSearch(string text) => BoardSearch = text;

    [BlexAction] private void OnSetWorkbenchSearch(string text) => WorkbenchSearch = text;

    [BlexAction]
    private void OnSetPaneOpen(string key, bool isOpen) => ClosedPanes = isOpen ? [.. ClosedPanes.Where(k => k != key)] : [.. ClosedPanes.Where(k => k != key), key];

    /// <summary>An accordion group of a pane, a board kind or a Workbench, opened or closed; the first of each pane starts open.</summary>
    [BlexAction]
    private void OnSetGroupOpen(string key, bool isOpen) => OpenGroups = [.. OpenGroups.Where(k => k != key && k != $"!{key}"), isOpen ? key : $"!{key}"];

    [BlexAction] private void OnSetTab(string tab) => Tab = tab;

    /// <summary>Shows every AI extension, or only the first three again.</summary>
    [BlexAction] private void OnToggleTools() => IsToolsOpen = IsToolsOpen is false;

    /// <summary>Whether a group is open: what the user chose, or open by default for the first one.</summary>
    public bool IsGroupOpen(string key, bool byDefault) => OpenGroups.Contains(key) || (byDefault && OpenGroups.Contains($"!{key}") is false);

    /// <summary>The cards hidden in this view: the ones the scenario's switch starts hidden, and the user's, less the ones brought back.</summary>
    public HashSet<string> Hidden(IEnumerable<string> fromSwitch) => [.. fromSwitch.Except(Restored).Union(Dismissed)];
}
