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

    private const string StartKey = "start";

    private static readonly TimeSpan confirmFor = TimeSpan.FromSeconds(2);

    private IReadOnlyList<RunningWorkbench>? workbenches;

    /// <summary>This folder's Workbench as bit last saw it run, while it doesn't run now.</summary>
    private KnownWorkbench? known;

    /// <summary>The row or button whose copy is confirmed for a moment.</summary>
    private string? copiedKey;
    private CancellationTokenSource? confirming;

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
            await RefreshAsync();
        }
        while (await timer.WaitForNextTickAsync(stopping.Token).AsTask().ContinueWith(t => t.IsCompletedSuccessfully && t.Result, TaskScheduler.Default));
    }

    private async Task RefreshAsync()
    {
        try
        {
            workbenches = await Finder.FindAsync(stopping.Token);
            known = workbenches.Any(w => w.IsThisFolder) ? null : Finder.KnownOfThisFolder();
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            Cli.Log.Write($"Couldn't read the running Workbenches: {exp}");
            workbenches ??= [];
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// Opens a page of a running Workbench in the browser. One that stopped since the last look gets what a stopped one
    /// gets: its name copied for the user's AI, which starts it (vscode-extension.md, Your Workbench).
    /// </summary>
    private async Task Open(RunningWorkbench workbench, string path, string? name = null, string? ask = null)
    {
        if (await Finder.IsUpAsync(workbench.Url, stopping.Token))
        {
            await Actions.OpenAsync(workbench.Url + (path.StartsWith('/') ? path : "/" + path));
            return;
        }

        await RefreshAsync();

        if (name is not null && ask is not null)
        {
            await CopyNameAsync(path, name, ask);
        }
        else
        {
            await CopyStartAsync();
        }
    }

    private Task OpenBoard(RunningWorkbench workbench, WorkbenchBoard board) => Open(workbench, BoardsPath + board.Id, board.Title, AskToOpen(board));

    private Task OpenPage(RunningWorkbench workbench, WorkbenchPage page) => Open(workbench, PagesPath + page.Key, page.Title, AskToOpen(page));

    private Task CopyBoardAsync(WorkbenchBoard board) => CopyNameAsync(BoardsPath + board.Id, board.Title, AskToOpen(board));

    private Task CopyPageAsync(WorkbenchPage page) => CopyNameAsync(PagesPath + page.Key, page.Title, AskToOpen(page));

    private string AskToOpen(WorkbenchBoard board) => L["Open the board “{0}”", board.Title];

    private string AskToOpen(WorkbenchPage page) => L["Open the page “{0}”", page.Title];

    private async Task CopyNameAsync(string key, string name, string ask)
    {
        await Actions.CopyForWorkbenchAsync(name, ask);
        await ConfirmAsync(key);
    }

    private async Task CopyStartAsync()
    {
        var ask = L[AskIdeas.StartWorkbench].Value;
        await Actions.CopyForWorkbenchAsync(ask, ask);
        await ConfirmAsync(StartKey);
    }

    private async Task ConfirmAsync(string key)
    {
        confirming?.Cancel();
        confirming = new();
        copiedKey = key;
        StateHasChanged();

        try
        {
            await Task.Delay(confirmFor, confirming.Token);
            copiedKey = null;
        }
        catch (TaskCanceledException)
        {
        }
    }

    /// <summary>This folder's tasks: a task is one session's, and a session works in one worktree. One that names no folder shows everywhere.</summary>
    private List<WorkbenchTask> TasksOf(RunningWorkbench workbench) => [.. workbench.Tasks
        .Where(t => t.WorkingTree is null ? workbench.IsThisFolder || workbenches!.Count == 1 : WorkbenchFinder.SameFolder(t.WorkingTree, Project.WorkingTree))
        .OrderByDescending(t => t.NeedsYou > 0)
        .ThenByDescending(t => t.IsOpen)
        .ThenByDescending(t => t.UpdatedAt)
        .Take(Compact ? 4 : 6)];

    private string TaskState(WorkbenchTask task) => task switch
    {
        { NeedsYou: 1 } => L["A question waits for you"],
        { NeedsYou: > 1 } => L["{0} questions wait for you", task.NeedsYou],
        { IsOpen: true, Steps: { Total: > 0 } steps } => L["Step {0} of {1}", Math.Min(steps.Done + 1, steps.Total), steps.Total],
        { IsOpen: true } => L["Working"],
        { Status: "done" } => L["Done"],
        _ => task.Status
    };

    public override void Dispose()
    {
        stopping.Cancel();
        confirming?.Cancel();
        base.Dispose();
    }
}
