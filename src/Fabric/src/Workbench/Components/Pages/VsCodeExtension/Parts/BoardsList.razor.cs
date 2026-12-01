using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The boards of every Workbench running from this repository or one of its worktrees, as each one's GET /api/boards lists
/// them, grouped by their kind in the Workbench's own order (WorkbenchBoardKind) and found by the search. Each opens its
/// latest version on the Workbench it runs on.
/// </summary>
public partial class BoardsList
{
    [Parameter, EditorRequired] public ExtensionBoard[] Boards { get; set; } = [];

    [Parameter, EditorRequired] public ExtensionWorkbench[] Workbenches { get; set; } = [];

    /// <summary>On the bit tab: each group's boards side by side as cards.</summary>
    [Parameter] public bool Wide { get; set; }

    private bool IsSearching => string.IsNullOrWhiteSpace(Store.BoardSearch) is false;

    private List<(WorkbenchBoardKind Kind, List<ExtensionBoard> Boards)> Groups =>
        [.. Boards.Where(Matches).GroupBy(board => board.Kind).OrderBy(group => group.Key).Select(group => (group.Key, group.OrderBy(board => board.DaysAgo).ToList()))];

    private string NoMatch => T($"No board matches “{Store.BoardSearch}”.", $"هیچ تابلویی با «{Store.BoardSearch}» جور نیست.");

    private void SetSearch(string? text) => Store.SetBoardSearch(text ?? string.Empty);

    private bool Matches(ExtensionBoard board)
    {
        if (IsSearching is false)
            return true;

        var text = Store.BoardSearch.Trim();

        return new[] { T(board.Title), T(board.Summary), T(board.VersionNote), FolderOf(board) }.Any(value => value.Contains(text, StringComparison.CurrentCultureIgnoreCase));
    }

    private string KindTitle(WorkbenchBoardKind kind) => kind switch
    {
        WorkbenchBoardKind.HowItWorks => T("How it works", "چطور کار می‌کند"),
        WorkbenchBoardKind.Comparison => T("Comparisons", "مقایسه‌ها"),
        WorkbenchBoardKind.Plan => T("Plans", "برنامه‌ها"),
        _ => T("Reports", "گزارش‌ها")
    };

    private ExtensionWorkbench WorkbenchOf(ExtensionBoard board) => Workbenches.First(workbench => workbench.Key == board.WorkbenchKey);

    private string FolderOf(ExtensionBoard board) => WorkbenchOf(board).Folder;

    /// <summary>/boards/{id} shows a board's latest version.</summary>
    private string LatestUrl(ExtensionBoard board) => $"{WorkbenchOf(board).Url}/boards/{board.Id}";

    private string LatestTitle(ExtensionBoard board) => T($"Opens version {board.Version}, the latest", $"نسخه‌ی {N(board.Version)}، آخرین نسخه، باز می‌شود");
}
