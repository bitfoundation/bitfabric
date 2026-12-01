using Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Data;

namespace Bit.Fabric.Workbench.Components.Pages.VsCodeExtension.Parts;

/// <summary>
/// The Workbenches running from this repository's working trees, found from the registration file each one writes when it
/// starts (bitfabric-internal specs/vscode-extension.md), never by trying ports. Each is named by its folder, says the task
/// its branch is for (a branch named user/issue/slug gives the issue, and the GitHub CLI its title), and links to its
/// Pages, Boards and Progress pages, with its pages and their review status (GET /api/pages).
/// </summary>
public partial class WorkbenchList
{
    [Parameter, EditorRequired] public ExtensionWorkbench[] Workbenches { get; set; } = [];

    private bool IsSearching => string.IsNullOrWhiteSpace(Store.WorkbenchSearch) is false;

    /// <summary>The shared Workbench first, then the worktrees' by folder, each with only the pages the search finds when it doesn't find the Workbench itself.</summary>
    private List<ExtensionWorkbench> Shown => [.. Workbenches.OrderByDescending(workbench => workbench.IsShared)
                                                             .ThenBy(workbench => workbench.Folder, StringComparer.OrdinalIgnoreCase)
                                                             .Select(Filter)
                                                             .OfType<ExtensionWorkbench>()];

    private string NoMatch => T($"Nothing matches “{Store.WorkbenchSearch}”.", $"چیزی با «{Store.WorkbenchSearch}» جور نیست.");

    private void SetSearch(string? text) => Store.SetWorkbenchSearch(text ?? string.Empty);

    private ExtensionWorkbench? Filter(ExtensionWorkbench workbench)
    {
        if (IsSearching is false)
            return workbench;

        var text = Store.WorkbenchSearch.Trim().TrimStart('#');

        bool Has(string? value) => value?.Contains(text, StringComparison.CurrentCultureIgnoreCase) is true;

        if (Has(workbench.Folder) || Has(workbench.Branch) || Has(workbench.Issue?.ToString(CultureInfo.InvariantCulture)) || (workbench.IssueTitle is { } title && Has(T(title))))
            return workbench;

        var pages = workbench.Pages.Where(page => Has(T(page.Title))).ToArray();

        return pages.Length == 0 ? null : workbench with { Pages = pages };
    }

    /// <summary>The task the Workbench's branch is for: its issue and title, or the branch itself, which the shared one on main says.</summary>
    private string TaskOf(ExtensionWorkbench workbench) => workbench switch
    {
        { Issue: { } issue, IssueTitle: { } title } => $"#{issue} {T(title)}",
        { Issue: { } issue } => $"#{issue}",
        { IsShared: true } => T("The project's main clone", "clone اصلی پروژه"),
        _ => workbench.Branch
    };

    private string StatusOf(ExtensionPageStatus status) => status switch
    {
        ExtensionPageStatus.Draft => T("Draft", "پیش‌نویس"),
        ExtensionPageStatus.InReview => T("In review", "در بازبینی"),
        ExtensionPageStatus.Approved => T("Approved", "تأیید شده"),
        _ => T("Built", "ساخته شده")
    };
}
