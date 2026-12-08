using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

public partial class WorkbenchPanel
{
    private static readonly TimeSpan refreshEvery = TimeSpan.FromSeconds(10);

    private const string PagesPath = "/pages/";
    private const string BoardsPath = "/boards/";
    private const string ProgressPath = "/progress";

    [Inject] private WorkbenchFinder Finder { get; set; } = default!;

    [Inject] private CliServices Cli { get; set; } = default!;

    private IReadOnlyList<RunningWorkbench>? workbenches;
    private readonly CancellationTokenSource stopping = new();

    protected override void OnAfterRender(bool firstRender)
    {
        if (firstRender)
        {
            _ = RefreshLoopAsync();
        }
    }

    private async Task RefreshLoopAsync()
    {
        using var timer = new PeriodicTimer(refreshEvery);

        do
        {
            try
            {
                workbenches = await Finder.FindAsync(stopping.Token);
            }
            catch (Exception exp) when (exp is not OperationCanceledException)
            {
                Cli.Log.Write($"Couldn't read the running Workbenches: {exp}");
                workbenches ??= [];
            }

            await InvokeAsync(StateHasChanged);
        }
        while (await timer.WaitForNextTickAsync(stopping.Token).AsTask().ContinueWith(t => t.IsCompletedSuccessfully && t.Result, TaskScheduler.Default));
    }

    /// <summary>This folder's tasks: a task is one session's, and a session works in one worktree. One that names no folder shows everywhere.</summary>
    private List<WorkbenchTask> TasksOf(RunningWorkbench workbench) => [.. workbench.Tasks
        .Where(t => t.WorkingTree is null ? workbench.IsThisFolder || workbenches!.Count == 1 : WorkbenchFinder.SameFolder(t.WorkingTree, Project.WorkingTree))
        .OrderByDescending(t => t.NeedsYou > 0)
        .ThenByDescending(t => t.IsOpen)
        .ThenByDescending(t => t.UpdatedAt)
        .Take(Compact ? 4 : 6)];

    private Task Open(RunningWorkbench workbench, string path) => Actions.OpenAsync(workbench.Url + (path.StartsWith('/') ? path : "/" + path));

    private static string TaskState(WorkbenchTask task) => task switch
    {
        { NeedsYou: 1 } => "A question waits for you",
        { NeedsYou: > 1 } => $"{task.NeedsYou} questions wait for you",
        { IsOpen: true, Steps: { Total: > 0 } steps } => $"Step {Math.Min(steps.Done + 1, steps.Total)} of {steps.Total}",
        { IsOpen: true } => "Working",
        { Status: "done" } => "Done",
        _ => task.Status
    };

    public override void Dispose()
    {
        stopping.Cancel();
        stopping.Dispose();
        base.Dispose();
    }
}
