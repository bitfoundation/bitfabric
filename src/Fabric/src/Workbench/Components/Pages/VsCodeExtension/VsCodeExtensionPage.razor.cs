using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// bit's VS Code extension, designed here before it is written (bitfabric-internal specs/vscode-extension.md): its view in
/// VS Code's sidebar, a webview built from bit BlazorUI on the theme's tokens, which the extension maps to VS Code's own
/// colors. It loads three things the way the extension would: the Workbenches running from the repository and its
/// worktrees, a newer bit Boilerplate, and the project itself from bit.json, so the Mixed state fails the first, finds no
/// release and reads the project. The page's switches set the rest: how many Workbenches run, the cards already hidden, the
/// telemetry consent, the stars, the release and the app.
/// </summary>
public partial class VsCodeExtensionPage
{
    public const string Key = "vscode-extension";
    public const string PanesKey = "panes";
    public const string TabsKey = "tabs";

    private ExtensionProject? project;
    private ExtensionWorkspace? workspace;
    private bool isLoading = true;
    private bool isFailed;
    private bool isWorkspaceFailed;

    private string Direction => WorkbenchPageCatalog.Find(Key)?.ResolveVariant(Scenario)?.Key ?? PanesKey;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender is false)
            return;

        await Load();
        StateHasChanged();
    }

    private async Task Load()
    {
        isLoading = true;
        isFailed = false;
        isWorkspaceFailed = false;

        var workbenches = Scenario.GetSwitch(ExtensionSamples.WorkbenchesSwitch) ?? ExtensionSamples.WorkbenchesSeveral;
        var isAppRunning = Scenario.GetSwitch(ExtensionSamples.AppSwitch) is not ExtensionSamples.AppStopped;
        var hasRelease = Scenario.GetSwitch(ExtensionSamples.UpdateSwitch) is not ExtensionSamples.UpdateCurrent;

        try
        {
            try
            {
                workspace = await ScenarioState.Load("vscode-workbenches", () => ExtensionSamples.Workspace(workbenches, isAppRunning),
                                                     () => ExtensionSamples.Workspace(ExtensionSamples.WorkbenchesNone, appRunning: false), CurrentCancellationToken);
            }
            catch (WorkbenchSimulatedException)
            {
                workspace = null;
                isWorkspaceFailed = true;
            }

            ExtensionRelease? release;

            try
            {
                release = await ScenarioState.Load<ExtensionRelease?>("vscode-release", () => hasRelease ? ExtensionSamples.Project(withRelease: true).Release : null, () => null, CurrentCancellationToken);
            }
            catch (WorkbenchSimulatedException)
            {
                // The notice only shows when the release is read; a failed read shows nothing.
                release = null;
            }

            project = await ScenarioState.Load<ExtensionProject?>("vscode-project", () => ExtensionSamples.Project(withRelease: false), () => null, CurrentCancellationToken);
            project = project is null ? null : project with { Release = release };
        }
        catch (WorkbenchSimulatedException)
        {
            isFailed = true;
        }
        catch (OperationCanceledException)
        {
            return;
        }

        isLoading = false;
    }
}
