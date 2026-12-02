using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension;

/// <summary>
/// What both of the extension's views load, the way the extension would: the Workbenches and apps running from the
/// repository and its worktrees, a newer bit Boilerplate, and the project itself from bit.json, so the Mixed state fails
/// the first, finds no release and reads the project. The page's switches set the rest: how many Workbenches and apps run,
/// the cards already hidden, the telemetry consent, the stars and the release.
/// </summary>
public abstract partial class ExtensionPageBase : WorkbenchComponentBase
{
    protected ExtensionProject? project;
    protected ExtensionWorkspace? workspace;
    protected bool isLoading = true;
    protected bool isFailed;
    protected bool isWorkspaceFailed;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender is false)
            return;

        await Load();
        StateHasChanged();
    }

    protected async Task Load()
    {
        isLoading = true;
        isFailed = false;
        isWorkspaceFailed = false;

        var workbenches = Scenario.GetSwitch(ExtensionSamples.WorkbenchesSwitch) ?? ExtensionSamples.WorkbenchesSeveral;
        var apps = Scenario.GetSwitch(ExtensionSamples.AppSwitch) ?? ExtensionSamples.AppSeveral;
        var hasRelease = Scenario.GetSwitch(ExtensionSamples.UpdateSwitch) is not ExtensionSamples.UpdateCurrent;

        try
        {
            try
            {
                workspace = await ScenarioState.Load("vscode-workbenches", () => ExtensionSamples.Workspace(workbenches, apps),
                                                     () => ExtensionSamples.Workspace(ExtensionSamples.WorkbenchesNone, ExtensionSamples.AppStopped), CurrentCancellationToken);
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
