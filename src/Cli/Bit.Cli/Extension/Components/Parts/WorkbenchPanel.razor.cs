using System.Globalization;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

/// <summary>
/// Every task, board and page of the project's Workbenches in one list, grouped as the Workbench groups them, with one search
/// over all of them. Those of a Workbench that doesn't run look faded, and picking one copies what to ask the AI, which
/// starts it (vscode-extension.md, Your Workbench).
/// </summary>
public partial class WorkbenchPanel
{
    private static readonly TimeSpan refreshEvery = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan confirmFor = TimeSpan.FromSeconds(2);

    /// <summary>How long a faded row says what was copied, once the dialog no longer shows.</summary>
    private static readonly TimeSpan noteFor = TimeSpan.FromSeconds(8);

    private const string PagesPath = "/pages/";
    private const string BoardsPath = "/boards/";
    private const string ProgressPath = "/progress";
    private const string StartKey = "start";

    [Inject] private WorkbenchFinder Finder { get; set; } = default!;

    [Inject] private CliServices Cli { get; set; } = default!;

    /// <summary>Its number among the bit tab's steps; none where it leads the tab.</summary>
    [Parameter] public int? Number { get; set; }

    private IReadOnlyList<RunningWorkbench>? workbenches;

    /// <summary>The project's Workbenches that bit saw run and that don't run now, with the tasks, boards and pages they had.</summary>
    private IReadOnlyList<KnownWorkbench> stopped = [];

    private Section tasks = Section.Empty;
    private Section boards = Section.Empty;
    private Section pages = Section.Empty;

    private string search = "";

    /// <summary>The groups shown whole rather than their first few.</summary>
    private readonly HashSet<string> opened = [];

    /// <summary>The row or button whose copy is confirmed for a moment.</summary>
    private string? copiedKey;
    private bool copiedToDelete;
    private CancellationTokenSource? confirming;

    private readonly CancellationTokenSource stopping = new();

    /// <summary>How many rows a group shows before "Show all"; a group only a little longer shows whole.</summary>
    private int Few => Compact ? 3 : 5;

    private bool Folds(Group group) => group.Entries.Count > Few + 2;

    private bool IsSearching => string.IsNullOrWhiteSpace(search) is false;

    /// <summary>The Workbench the section headers open: this folder's when it runs, else another that runs.</summary>
    private RunningWorkbench? Primary => workbenches?.FirstOrDefault();

    private bool HasFaded => tasks.Entries.Concat(boards.Entries).Concat(pages.Entries).Any(e => e.Running is null);

    private bool IsEmpty => tasks.Count + boards.Count + pages.Count == 0;

    private string AiName => Ai?.Name ?? L["your AI, mid-sentence"];

    private string CopiedNote => Project.WorkbenchCopyNoteHidden is false ? L["Copied"]
        : copiedToDelete ? L["Copied! Paste the instructions into {0}'s chat to delete it.", AiName]
        : L["Copied! Paste the instructions into {0}'s chat to run it (it isn't running right now).", AiName];

    private string Title => Number is 2 && Compact is false ? L["2. Your Workbench"] : L["Your Workbench"];

    private IEnumerable<(Section Section, string Kind, string Name, string Path)> Sections =>
    [
        (tasks, "tasks", L["Progress"], ProgressPath),
        (boards, "boards", L["Boards"], BoardsPath),
        (pages, "pages", L["Pages"], PagesPath)
    ];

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
            stopped = Finder.Stopped(workbenches);
            Build();
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            Cli.Log.Write($"Couldn't read the running Workbenches: {exp}");
            workbenches ??= [];
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>
    /// One list from every Workbench, this folder's first and the running before the stopped, so a board or a page two of them
    /// have is taken from the first. Groups keep the order the Workbench lists them in.
    /// </summary>
    private void Build()
    {
        List<(RunningWorkbench? Running, IReadOnlyList<WorkbenchBoard> Boards, IReadOnlyList<WorkbenchPage> Pages)> sources =
        [
            .. workbenches!.Where(w => w.IsThisFolder).Select(w => ((RunningWorkbench?)w, w.Boards, w.Pages)),
            .. stopped.Where(k => k.IsThisFolder).Select(k => ((RunningWorkbench?)null, k.Boards, k.Pages)),
            .. workbenches!.Where(w => w.IsThisFolder is false).Select(w => ((RunningWorkbench?)w, w.Boards, w.Pages)),
            .. stopped.Where(k => k.IsThisFolder is false).Select(k => ((RunningWorkbench?)null, k.Boards, k.Pages))
        ];

        // A task of a stopped Workbench shows faded, as it was last read; only one that runs can take the user's answer.
        tasks = Section.Of("tasks", workbenches!
            .SelectMany(w => w.Tasks.Where(t => Finder.Shows(t, w.IsThisFolder, workbenches!.Count == 1)).Select(t => (Running: (RunningWorkbench?)w, Source: w.Url, Task: t)))
            .Concat(stopped.SelectMany(k => k.Tasks.Where(t => Finder.Shows(t, k.IsThisFolder, workbenches!.Count + stopped.Count == 1)).Select(t => (Running: (RunningWorkbench?)null, Source: k.WorkingTree, Task: t))))
            .OrderByDescending(x => x.Running is not null && x.Task.NeedsYou > 0)
            .ThenByDescending(x => x.Task.IsOpen)
            .ThenByDescending(x => x.Task.UpdatedAt)
            .Select(x => new Entry($"task:{x.Source}:{x.Task.Id}", x.Task.Title, null, TaskState(x.Task),
                                   x.Task.NeedsYou > 0 ? BitIconName.Ringer : x.Task.IsOpen ? BitIconName.Sync : BitIconName.CheckMark,
                                   x.Running, x.Task.Page, L[AskIdeas.StartWorkbench], null, null, x.Running is not null && x.Task.NeedsYou > 0)));

        boards = Section.Of("boards", sources
            .SelectMany(s => s.Boards.Select(b => (s.Running, Board: b)))
            .DistinctBy(x => x.Board.Id)
            .Select(x => new Entry($"board:{x.Board.Id}", x.Board.Title, x.Board.Summary, x.Board.Version is { } version ? $"v{version.Number}" : null,
                                   BitIconName.BulletedList, x.Running, BoardsPath + x.Board.Id, L["Open the board “{0}”", x.Board.Title], x.Board.Group,
                                   x.Board.Kind is "guide" ? null : L["Delete the board “{0}”", x.Board.Title])));

        pages = Section.Of("pages", sources
            .SelectMany(s => s.Pages.Select(p => (s.Running, Page: p)))
            .DistinctBy(x => x.Page.Key)
            .Select(x => new Entry($"page:{x.Page.Key}", x.Page.Title, null, x.Page.StatusText is { } status ? L[status].Value : null,
                                   BitIconName.Page, x.Running, PagesPath + x.Page.Key, L["Open the page “{0}”", x.Page.Title], x.Page.Group,
                                   L["Delete the page “{0}”", x.Page.Title])));
    }

    /// <summary>The section's groups as they show: on a search, only what matches, in full; otherwise each group's first few, or all of it once opened.</summary>
    private IEnumerable<(Group Group, IReadOnlyList<Entry> Shown)> Visible(Section section)
    {
        foreach (var group in section.Groups)
        {
            if (IsSearching)
            {
                var matches = group.Entries.Where(e => Matches(e, group)).ToList();

                if (matches.Count > 0)
                    yield return (group, matches);
            }
            else
            {
                yield return (group, Folds(group) is false || opened.Contains(group.Key) ? group.Entries : [.. group.Entries.Take(Few)]);
            }
        }
    }

    private bool Matches(Entry entry, Group group)
    {
        var compare = CultureInfo.CurrentCulture.CompareInfo;
        const CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        var term = search.Trim();

        return compare.IndexOf(entry.Title, term, options) >= 0
               || (entry.Detail is { } detail && compare.IndexOf(detail, term, options) >= 0)
               || (group.Title is { } title && compare.IndexOf(title, term, options) >= 0);
    }

    private bool NothingMatches => IsSearching && new[] { tasks, boards, pages }.All(s => Visible(s).Any() is false);

    private void Toggle(Group group)
    {
        if (opened.Remove(group.Key) is false)
        {
            opened.Add(group.Key);
        }
    }

    private Task Pick(Entry entry) => entry.Running is { } workbench ? Open(workbench, entry.Path, entry.Key, entry.Ask) : CopyAskAsync(entry.Key, entry.Ask);

    /// <summary>
    /// Opens a page of a running Workbench in the browser. One that stopped since the last look gets what a stopped one
    /// gets: what to ask the user's AI, copied, since the AI starts it.
    /// </summary>
    private async Task Open(RunningWorkbench workbench, string path, string? key = null, string? ask = null)
    {
        if (await Finder.IsUpAsync(workbench.Url, stopping.Token))
        {
            await Actions.OpenAsync(workbench.Url + (path.StartsWith('/') ? path : "/" + path));
            return;
        }

        await RefreshAsync();
        await CopyAskAsync(key ?? StartKey, ask ?? L[AskIdeas.StartWorkbench]);
    }

    private Task CopyStartAsync() => CopyAskAsync(StartKey, L[AskIdeas.StartWorkbench]);

    /// <summary>Copies what to ask the AI to delete a board or a page: bit changes none of the project's files itself.</summary>
    private async Task DeleteAsync(Entry entry)
    {
        await Actions.CopyForWorkbenchAsync(entry.DeleteAsk!, AskNoteKind.Delete);
        await ConfirmAsync(entry.Key, toDelete: true);
    }

    private async Task CopyAskAsync(string key, string ask)
    {
        await Actions.CopyForWorkbenchAsync(ask);
        await ConfirmAsync(key);
    }

    private async Task ConfirmAsync(string key, bool toDelete = false)
    {
        confirming?.Cancel();
        confirming = new();
        copiedKey = key;
        copiedToDelete = toDelete;
        StateHasChanged();

        try
        {
            await Task.Delay(Project.WorkbenchCopyNoteHidden && key is not StartKey ? noteFor : confirmFor, confirming.Token);
            copiedKey = null;
        }
        catch (TaskCanceledException)
        {
        }
    }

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

    /// <summary>
    /// A task, a board or a page as the list shows it. <see cref="Running"/> is the Workbench it opens on, null when its
    /// Workbench doesn't run; <see cref="Ask"/> is what to ask the AI then, and <see cref="DeleteAsk"/> what to ask to delete it.
    /// </summary>
    private sealed record Entry(string Key, string Title, string? Detail, string? Meta, string IconName, RunningWorkbench? Running, string Path, string Ask, string? GroupTitle, string? DeleteAsk = null, bool Waits = false);

    private sealed record Group(string Key, string? Title, IReadOnlyList<Entry> Entries);

    private sealed record Section(IReadOnlyList<Group> Groups)
    {
        public static Section Empty { get; } = new([]);

        public IEnumerable<Entry> Entries => Groups.SelectMany(g => g.Entries);

        public int Count => Groups.Sum(g => g.Entries.Count);

        /// <summary>The entries in their groups, in the order each group first shows up.</summary>
        public static Section Of(string name, IEnumerable<Entry> entries)
            => new([.. entries.GroupBy(e => e.GroupTitle ?? "").Select(g => new Group($"{name}:{g.Key}", g.Key.Length > 0 ? g.Key : null, [.. g]))]);
    }
}
