using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The bit tab: a webview panel in VS Code's editor area, where README.md opens, the wide counterpart of the sidebar. The
/// project at the top with the Workbench and the star, what's new in bit, then the prompts and the boards beside the running
/// apps, the agents' tasks, the Workbenches' pages and the settings. It shows the loading, failed and not-a-bit-project
/// states too.
/// </summary>
public partial class ExtensionHome
{
    [Parameter] public ExtensionProject? Project { get; set; }

    [Parameter] public ExtensionWorkspace? Workspace { get; set; }

    [Parameter] public bool IsLoading { get; set; }

    [Parameter] public bool IsFailed { get; set; }

    [Parameter] public bool IsWorkspaceFailed { get; set; }

    [Parameter] public EventCallback OnRetry { get; set; }

    private bool isStarring;

    protected override void OnInitialized()
    {
        Subscribe(Store);
    }

    /// <summary>The Workbench every chat shares, which the "Open the Workbench" button opens.</summary>
    private ExtensionWorkbench? SharedWorkbench => Workspace?.Workbenches.FirstOrDefault(workbench => workbench.IsShared);

    private int? PromptCount(IReadOnlySet<string> hidden) => CountOf(Project?.Prompts.Count(prompt => hidden.Contains(ExtensionSamples.PromptCard(prompt.Key)) is false));

    /// <summary>A section's count, or nothing for none.</summary>
    private static int? CountOf(int? count) => count is > 0 ? count : null;

    /// <summary>One star for bit, as the user: behind it, bitplatform and bitfabric are both starred (See StarCard).</summary>
    private async Task Star()
    {
        isStarring = true;

        try
        {
            await ScenarioState.Save(CurrentCancellationToken);
            await Task.Delay(HasGitHub ? 500 : 1200, CurrentCancellationToken);
            Store.Star();
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            isStarring = false;
        }
    }
}
