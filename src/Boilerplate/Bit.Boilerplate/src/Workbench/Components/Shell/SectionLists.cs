namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// The items of each section's side panel (<see cref="SectionSidebar"/>), built in one place so a search in one section finds
/// what the others hold too.
/// </summary>
public static class SectionLists
{
    /// <summary>The pages by category, found by their descriptions, addresses, switches and the components they show off too.</summary>
    public static List<SectionListGroup> Pages(IStringLocalizer<WorkbenchStrings> localizer, Func<WorkbenchPageInfo, string?> queryOf)
        => [.. WorkbenchPageCatalog.Pages.GroupBy(page => page.CategoryKey).Select(group => new SectionListGroup(
            localizer[group.Key],
            [.. group.Select(page => new SectionListItem(page.Key,
                                                         localizer[page.TitleKey],
                                                         localizer[page.DescriptionKey],
                                                         page.IconName,
                                                         $"{WorkbenchUrls.Page(page.Key)}{queryOf(page)}",
                                                         SearchText: SearchTextOf(page),
                                                         DeletePrompt: localizer[nameof(WorkbenchStrings.DeletePagePrompt), localizer[page.TitleKey]]))]))];

    // Not through the localizer: it records what it reads as shown, and Edit text would trace a picked text to these.
    private static string SearchTextOf(WorkbenchPageInfo page)
        => string.Join(' ', [page.Key, .. page.Showcases, .. page.Switches.SelectMany(s => s.Options.Select(option => option.TextKey).Prepend(s.NameKey)).Select(key => WorkbenchStrings.ResourceManager.GetString(key))]);

    /// <summary>The boards by kind; a guide comes with the project, so only the agent's own boards can be deleted.</summary>
    public static List<SectionListGroup> Boards(IStringLocalizer<WorkbenchStrings> localizer)
        => [.. WorkbenchBoardCatalog.Groups.Select(group => new SectionListGroup(
            localizer[WorkbenchBoardCatalog.TitleKeyOf(group.Kind)],
            [.. group.Boards.Select(board => new SectionListItem(board.Id,
                                                                localizer[board.TitleKey],
                                                                localizer[board.SummaryKey],
                                                                board.IconName,
                                                                WorkbenchUrls.Board(board.Id),
                                                                board.Tone,
                                                                DeletePrompt: group.Kind is WorkbenchBoardKind.Guide ? null : localizer[nameof(WorkbenchStrings.DeleteBoardPrompt), localizer[board.TitleKey]]))]))];

    /// <summary>The tasks under their headings: what needs the user first, then what runs, then what is over.</summary>
    public static IEnumerable<(string TitleKey, List<WorkbenchProgressTask> Tasks)> ProgressGroups(IReadOnlyList<WorkbenchProgressTask> tasks)
    {
        (string, List<WorkbenchProgressTask>)[] groups =
        [
            (nameof(WorkbenchStrings.ProgressGroupNeedsYou), [.. tasks.Where(t => t.NeedsYouCount > 0).OrderByDescending(t => t.UpdatedAt)]),
            (nameof(WorkbenchStrings.ProgressGroupWorking), [.. tasks.Where(t => t.IsFinished is false && t.NeedsYouCount == 0).OrderByDescending(t => t.UpdatedAt)]),
            (nameof(WorkbenchStrings.ProgressGroupFinished), [.. tasks.Where(t => t.IsFinished).OrderByDescending(t => t.UpdatedAt)])
        ];

        return groups.Where(group => group.Item2.Count > 0);
    }

    /// <summary>The tasks by state, each with what it waits for and how far it is, found by its summary, agent and steps too.</summary>
    public static List<SectionListGroup> Progress(IStringLocalizer<WorkbenchStrings> localizer, IReadOnlyList<WorkbenchProgressTask> tasks)
        => [.. ProgressGroups(tasks).Select(group => new SectionListGroup(
            localizer[group.TitleKey],
            [.. group.Tasks.Select(task => new SectionListItem(task.Id,
                                                             task.Title,
                                                             localizer[nameof(WorkbenchStrings.ProgressStepsDone), task.CompletedCount, task.Steps.Length],
                                                             StatusIconOf(task),
                                                             WorkbenchUrls.ProgressTask(task.Id),
                                                             StatusToneOf(task),
                                                             SearchText: $"{task.Summary} {task.Agent} {string.Join(" ", task.Steps.Select(step => step.Text))}",
                                                             Badge: task.NeedsYouCount > 0 ? task.NeedsYouCount.ToString(CultureInfo.CurrentCulture) : null))]))];

    public static string StatusIconOf(WorkbenchProgressTask task) => task.NeedsYouCount > 0 ? BitIconName.Ringer : task.Status switch
    {
        WorkbenchProgressStatus.Done => BitIconName.CheckMark,
        WorkbenchProgressStatus.Failed => BitIconName.ErrorBadge,
        WorkbenchProgressStatus.Stopped => BitIconName.CircleStop,
        _ => BitIconName.Sync
    };

    public static string StatusToneOf(WorkbenchProgressTask task) => task.NeedsYouCount > 0 ? "warning" : task.Status switch
    {
        WorkbenchProgressStatus.Done => "success",
        WorkbenchProgressStatus.Failed => "error",
        WorkbenchProgressStatus.Stopped => "tertiary",
        _ => "primary"
    };
}
