using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// bit's view in VS Code's sidebar, a webview: the project at the top, then either one column of cards and panes, VS Code's
/// own way, or three tabs (Start, Workbench, Settings), the page's two design options. It shows the loading, failed and
/// not-a-bit-project states too.
/// </summary>
public partial class ExtensionSidebar
{
    [Parameter] public ExtensionProject? Project { get; set; }

    [Parameter] public ExtensionWorkspace? Workspace { get; set; }

    [Parameter] public bool IsLoading { get; set; }

    [Parameter] public bool IsFailed { get; set; }

    [Parameter] public bool IsWorkspaceFailed { get; set; }

    [Parameter] public bool IsTabs { get; set; }

    [Parameter] public EventCallback OnRetry { get; set; }

    protected override void OnInitialized()
    {
        Subscribe(Store);
    }

    private string Consent => Scenario.GetSwitch(ExtensionSamples.ConsentSwitch) ?? ExtensionSamples.ConsentOn;

    private bool WasStarred => Scenario.GetSwitch(ExtensionSamples.StarSwitch) is ExtensionSamples.StarStarred;

    private bool HasGitHub => Scenario.GetSwitch(ExtensionSamples.StarSwitch) is not ExtensionSamples.StarNoGitHub;

    /// <summary>The cards hidden in this view: the ones the Cards and Stars switches start hidden, and the user's.</summary>
    private HashSet<string> Hidden => Store.Hidden([.. Scenario.GetSwitch(ExtensionSamples.CardsSwitch) switch
    {
        ExtensionSamples.CardsSome => ExtensionSamples.SomeHidden,
        ExtensionSamples.CardsAll => [ExtensionSamples.AiToolsCard, .. (Project?.Prompts ?? []).Select(prompt => ExtensionSamples.PromptCard(prompt.Key))],
        _ => []
    }, .. Scenario.GetSwitch(ExtensionSamples.StarSwitch) is ExtensionSamples.StarHidden ? [ExtensionSamples.StarCard] : Array.Empty<string>()]);

    /// <summary>The view's own Settings action opens the settings: their tab, or their pane, unfolded.</summary>
    private void OpenSettings()
    {
        Store.SetTab("settings");
        Store.SetPaneOpen("settings", true);
    }
}
