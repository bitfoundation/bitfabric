using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The tasks the agents keep on the Progress page of each Workbench (GET /api/progress), each a link to its page there:
/// one waiting for the user's answer first, then the ones running, then the finished ones.
/// </summary>
public partial class TasksList
{
    [Parameter, EditorRequired] public ExtensionTask[] Tasks { get; set; } = [];

    [Parameter, EditorRequired] public ExtensionWorkbench[] Workbenches { get; set; } = [];

    private IEnumerable<ExtensionTask> Ordered => Tasks.OrderBy(task => task.State);

    private string UrlOf(ExtensionTask task) => Workbenches.First(workbench => workbench.Key == task.WorkbenchKey).Url;

    private static string IconOf(ExtensionTask task) => task.State switch
    {
        ExtensionTaskState.Waiting => BitIconName.Ringer,
        ExtensionTaskState.Working => BitIconName.Sync,
        _ => BitIconName.CheckMark
    };

    private string StateOf(ExtensionTask task) => task.State switch
    {
        ExtensionTaskState.Waiting => task.Questions == 1
            ? T("A question waits for you", "یک سؤال منتظر شماست")
            : T($"{task.Questions} questions wait for you", $"{N(task.Questions)} سؤال منتظر شماست"),
        ExtensionTaskState.Working => T($"Step {task.Done + 1} of {task.Steps}", $"قدم {N(task.Done + 1)} از {N(task.Steps)}"),
        _ => T("Done", "تمام شد")
    };
}
