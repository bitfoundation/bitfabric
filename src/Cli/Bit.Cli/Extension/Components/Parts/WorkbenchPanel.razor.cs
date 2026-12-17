using System.Globalization;
using Bit.BlazorUI;
using Microsoft.AspNetCore.Components;

namespace Bit.Cli.Extension.Components.Parts;

/// <summary>
/// Every task, board and page of the project's Workbenches, and every board and page of its branches, the ones only on
/// origin included, in one list, grouped as the Workbench groups them, with one search over all of them. Those of a
/// Workbench that doesn't run look faded, and picking one copies what to ask the AI, which starts it, checking out its
/// branch first where no folder has it (vscode-extension.md, Your Workbench; bitfabric#826).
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

    [Inject] private WorkbenchBranches Branches { get; set; } = default!;

    [Inject] private CliServices Cli { get; set; } = default!;

    /// <summary>Its number among the bit tab's steps; none where it leads the tab.</summary>
    [Parameter] public int? Number { get; set; }

    private IReadOnlyList<RunningWorkbench>? workbenches;

    /// <summary>The project's Workbenches that bit saw run and that don't run now, with the tasks, boards and pages they had.</summary>
    private IReadOnlyList<KnownWorkbench> stopped = [];

    /// <summary>The project's branches with the boards and pages their Workbench lists, but those whose Workbench runs.</summary>
    private IReadOnlyList<WorkbenchBranch> branches = [];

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
            branches = WorkbenchBranches.Besides(await ReadBranchesAsync(), workbenches);
            Build();
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            Cli.Log.Write($"Couldn't read the running Workbenches: {exp}");
            workbenches ??= [];
        }

        await InvokeAsync(StateHasChanged);
    }

    /// <summary>The branches as git has them, after a fetch now and then; those it last read when git fails, so the Workbenches still show.</summary>
    private async Task<IReadOnlyList<WorkbenchBranch>> ReadBranchesAsync()
    {
        try
        {
            return await Branches.ReadAsync(stopping.Token);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            Cli.Log.Write($"Couldn't read the project's branches: {exp}");
            return branches;
        }
    }

    /// <summary>
    /// One list from every Workbench, this folder's first and the running before the stopped, then from every branch, so a
    /// board two of them have is the newer one and a page two of them have is taken from the first. Groups keep the order
    /// the Workbench lists them in.
    /// </summary>
    private void Build()
    {
        List<Source> sources =
        [
            .. workbenches!.Where(w => w.IsThisFolder).Select(w => new Source(w, null, w.Boards, w.Pages)),
            .. stopped.Where(k => k.IsThisFolder).Select(k => new Source(null, null, k.Boards, k.Pages)),
            .. workbenches!.Where(w => w.IsThisFolder is false).Select(w => new Source(w, null, w.Boards, w.Pages) { Elsewhere = w.Branch }),
            .. stopped.Where(k => k.IsThisFolder is false).Select(k => new Source(null, null, k.Boards, k.Pages) { Elsewhere = k.Branch }),
            .. branches.Select(b => new Source(null, b, b.Boards, b.Pages) { Elsewhere = ElsewhereThan(b) })
        ];

        // A task of a stopped Workbench shows faded, as it was last read; only one that runs can take the user's answer.
        tasks = Section.Of("tasks", WorkbenchFinder.AllTasks(workbenches!, stopped)
            .OrderByDescending(x => x.Running is not null && x.Task.NeedsYou > 0)
            .ThenByDescending(x => x.Task.IsOpen)
            .ThenByDescending(x => x.Task.UpdatedAt)
            .Select(x => new Entry($"task:{x.Source}:{x.Task.Id}", x.Task.Title, null, TaskState(x.Task),
                                   x.Task.NeedsYou > 0 ? BitIconName.Ringer : x.Task.IsOpen ? BitIconName.Sync : BitIconName.CheckMark,
                                   x.Running, x.Task.Page, L[AskIdeas.StartWorkbench], null, null, x.Running is not null && x.Task.NeedsYou > 0)));

        boards = Section.Of("boards", WorkbenchFinder.NewestBoards(sources.SelectMany(s => s.Boards.Select(b => (s, b))))
            .Select(x => new Entry($"board:{x.Board.Id}", x.Board.Title, x.Board.Summary, Meta(x.Board.Version is { } version ? $"v{version.Number}" : null, x.Source.Branch),
                                   BitIconName.BulletedList, x.Source.Running, BoardsPath + x.Board.Id,
                                   x.Source.Elsewhere is { } branch
                                       ? L["Start the Workbench of the branch “{0}”, checking it out if no folder has it, and open its board “{1}”", branch, x.Board.Title]
                                       : L["Open the board “{0}”", x.Board.Title],
                                   x.Board.Group,
                                   x.Board.Kind is "guide" || ElsewhereThan(x.Source.Branch) is not null ? null : L["Delete the board “{0}”", x.Board.Title].Value)));

        pages = Section.Of("pages", sources
            .SelectMany(s => s.Pages.Select(p => (Source: s, Page: p)))
            .DistinctBy(x => x.Page.Key)
            .Select(x => new Entry($"page:{x.Page.Key}", x.Page.Title, null, Meta(x.Page.StatusText is { } status ? L[status].Value : null, x.Source.Branch),
                                   BitIconName.Page, x.Source.Running, PagesPath + x.Page.Key,
                                   x.Source.Elsewhere is { } branch
                                       ? L["Start the Workbench of the branch “{0}”, checking it out if no folder has it, and open its page “{1}”", branch, x.Page.Title]
                                       : L["Open the page “{0}”", x.Page.Title],
                                   x.Page.Group,
                                   ElsewhereThan(x.Source.Branch) is not null ? null : L["Delete the page “{0}”", x.Page.Title].Value)));
    }

    /// <summary>A row's version or status, and the branch it comes from when no Workbench lists it.</summary>
    private static string? Meta(string? meta, WorkbenchBranch? branch)
        => branch is null ? meta : string.Join(" · ", new[] { meta, branch.Name }.OfType<string>());

    /// <summary>
    /// The name of the branch a board or a page comes from when that isn't the one this window's folder has checked out: the AI
    /// starts that branch's Workbench, from the folder that has it or after checking it out. Bit deletes nothing on another branch.
    /// </summary>
    private string? ElsewhereThan(WorkbenchBranch? branch)
        => branch is not null && WorkbenchFinder.SameFolder(branch.WorkingTree, Project.WorkingTree) is false ? branch.Name : null;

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

    /// <summary>
    /// Where boards and pages come from: a running Workbench, one bit saw run, or a branch as git has it. <see cref="Elsewhere"/>
    /// is the branch whose Workbench the AI starts for one of its rows, when that isn't this folder's.
    /// </summary>
    private sealed record Source(RunningWorkbench? Running, WorkbenchBranch? Branch, IReadOnlyList<WorkbenchBoard> Boards, IReadOnlyList<WorkbenchPage> Pages)
    {
        public string? Elsewhere { get; init; }
    }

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
