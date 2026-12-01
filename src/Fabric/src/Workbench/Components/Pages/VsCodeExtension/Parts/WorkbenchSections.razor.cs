using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>The panes of what runs from the repository: its running apps, the agents' tasks, the boards and the Workbenches' pages.</summary>
public partial class WorkbenchSections
{
    /// <summary>What the running Workbenches have; null while it can't be read.</summary>
    [Parameter] public ExtensionWorkspace? Workspace { get; set; }

    [Parameter] public bool IsFailed { get; set; }

    [Parameter] public EventCallback OnRetry { get; set; }

    /// <summary>The questions the agents wait on the user for, which the Progress pane counts.</summary>
    private int? WaitingCount => CountOf(Workspace?.Tasks.Sum(task => task.Questions));

    /// <summary>A pane's count, or nothing for none.</summary>
    private static int? CountOf(int? count) => count is > 0 ? count : null;
}
