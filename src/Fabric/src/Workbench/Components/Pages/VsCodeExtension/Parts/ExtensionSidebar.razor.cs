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

    private HashSet<string> Hidden => HiddenCards(Project);

    /// <summary>The view's own Settings action opens the settings: their tab, or their pane, unfolded.</summary>
    private void OpenSettings()
    {
        Store.SetTab("settings");
        Store.SetPaneOpen("settings", true);
    }
}
