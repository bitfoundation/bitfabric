namespace Boilerplate.Workbench.Components.Shell;

/// <summary>
/// The side panel of every section (pages, boards and tasks), the same in each: a search over the items' titles, the
/// line under them and what else they hold, then the items in groups with the open one marked, and the section's overview
/// first where it has one. A long group shows its first few until it is opened, and a search finds what the other sections
/// hold too, under their names. A board or a page the agent made can be deleted: the agent deletes it, so its button shows
/// what to ask it. The header's first button folds the panel away on a desktop and opens it over the page on a smaller
/// screen, where following a link closes it.
/// </summary>
public partial class SectionSidebar
{
    /// <summary>How many items a group shows before "Show all"; a group only a little longer shows whole.</summary>
    private const int Few = 8;

    [AutoInject] private WorkbenchReviewSession reviewSession = default!;
    [AutoInject] private Clipboard clipboard = default!;

    private string? searchText;
    // The groups shown whole, by title.
    private readonly HashSet<string> openGroups = [];
    private bool isDeleteOpen;
    private string? deletePrompt;
    private bool isPromptCopied;
    private bool isSearchingContent;
    // The keys of the items whose content matched the search, from SearchContent; empty when it has none.
    private IReadOnlySet<string> contentMatches = new HashSet<string>();
    private CancellationTokenSource? contentSearch;

    /// <summary>The section the panel is in, whose search finds the other sections' items after its own.</summary>
    [Parameter] public WorkbenchSection Section { get; set; }

    /// <summary>The name of the panel as a landmark, like the section's name.</summary>
    [Parameter] public string? AriaLabel { get; set; }

    [Parameter] public string? SearchPlaceholder { get; set; }

    /// <summary>The section's overview, listed first and marked while no item is open.</summary>
    [Parameter] public SectionListItem? Overview { get; set; }

    [Parameter] public IReadOnlyList<SectionListGroup> Groups { get; set; } = [];

    /// <summary>The key of the item that is open; none while the overview is.</summary>
    [Parameter] public string? CurrentKey { get; set; }

    /// <summary>
    /// Finds the items whose content holds a search beyond what <see cref="SectionListItem.SearchText"/> carries, such as a
    /// board's text, and returns their keys.
    /// </summary>
    [Parameter] public Func<string, CancellationToken, Task<IReadOnlySet<string>>>? SearchContent { get; set; }

    /// <summary>Raised when a link is followed.</summary>
    [Parameter] public EventCallback OnNavigate { get; set; }

    private bool IsSearching => string.IsNullOrWhiteSpace(searchText) is false;

    private IEnumerable<SectionListGroup> FilteredGroups => IsSearching is false
        ? Groups.Where(group => group.Items.Count > 0)
        : Groups.Select(group => group with { Items = [.. group.Items.Where(Matches)] }).Where(group => group.Items.Count > 0);

    private bool Matches(SectionListItem item) => MatchesText(item) || contentMatches.Contains(item.Key);

    private bool MatchesText(SectionListItem item)
    {
        var term = Normalize(searchText);

        return Normalize(item.Title).Contains(term, StringComparison.CurrentCultureIgnoreCase)
            || Normalize(item.Meta).Contains(term, StringComparison.CurrentCultureIgnoreCase)
            || Normalize(item.SearchText).Contains(term, StringComparison.CurrentCultureIgnoreCase);
    }

    private bool IsCurrent(SectionListItem item) => string.Equals(item.Key, CurrentKey, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The groups as they show: the section's own, each long one folded to its first few unless it was opened or holds the
    /// open item, and on a search, every match, then the other sections' matches.
    /// </summary>
    private IEnumerable<ShownGroup> ShownGroups
    {
        get
        {
            foreach (var group in FilteredGroups)
            {
                if (IsSearching || group.Items.Count <= Few + 2 || group.Items.Skip(Few).Any(IsCurrent))
                {
                    yield return new(group.Title, group.Items.Count, group.Items, IsOpen: null);
                }
                else
                {
                    var isOpen = openGroups.Contains(group.Title);
                    yield return new(group.Title, group.Items.Count, isOpen ? group.Items : [.. group.Items.Take(Few)], isOpen);
                }
            }

            if (IsSearching is false)
                yield break;

            foreach (var section in WorkbenchSections.All.Where(s => s is not WorkbenchSection.Home && s != Section))
            {
                List<SectionListItem> matches = [.. ItemsOf(section).Where(MatchesText)];

                if (matches.Count > 0)
                {
                    yield return new(Localizer[nameof(WorkbenchStrings.SearchAlsoIn), Localizer[WorkbenchSections.TextKeyOf(section)]], matches.Count, matches, IsOpen: null, IsElsewhere: true);
                }
            }
        }
    }

    private IEnumerable<SectionListItem> ItemsOf(WorkbenchSection section) => (section switch
    {
        WorkbenchSection.Pages => SectionLists.Pages(Localizer, _ => WorkbenchStore.OtherPageQueryString),
        WorkbenchSection.Boards => SectionLists.Boards(Localizer),
        WorkbenchSection.Progress => SectionLists.Progress(Localizer, reviewSession.ShownTasks),
        _ => []
    }).SelectMany(group => group.Items);

    private void Toggle(string group)
    {
        if (openGroups.Remove(group) is false)
        {
            openGroups.Add(group);
        }
    }

    private void AskToDelete(string prompt)
    {
        deletePrompt = prompt;
        isPromptCopied = false;
        isDeleteOpen = true;
    }

    private async Task CopyDeletePrompt()
    {
        // A browser can refuse the clipboard to a copy that arrives after a server round trip; Safari always does.
        try
        {
            await clipboard.WriteText(deletePrompt ?? string.Empty);
        }
        catch (JSException)
        {
            SnackBarService.Error(Localizer[nameof(WorkbenchStrings.CopyFailed)]);
            return;
        }

        isPromptCopied = true;
    }

    /// <summary>
    /// Matches Persian typed with an Arabic keyboard and text with or without its zero-width non-joiners the same: Arabic
    /// yeh and kaf as Persian's, and the non-joiner left out.
    /// </summary>
    public static string Normalize(string? text) => (text ?? string.Empty).Trim()
        .Replace('ي', 'ی').Replace('ك', 'ک').Replace("‌", string.Empty, StringComparison.Ordinal);

    private async Task Search(string? text)
    {
        searchText = text;

        contentSearch?.Cancel();
        contentMatches = new HashSet<string>();

        if (SearchContent is null || IsSearching is false)
        {
            isSearchingContent = false;
            return;
        }

        var search = contentSearch = new CancellationTokenSource();
        isSearchingContent = true;

        try
        {
            var matches = await SearchContent(Normalize(text), search.Token);

            if (search.IsCancellationRequested is false)
            {
                contentMatches = matches;
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(search, contentSearch))
            {
                isSearchingContent = false;
            }
        }
    }

    private async Task Navigated()
    {
        WorkbenchStore.CloseSidePanel();

        await OnNavigate.InvokeAsync();
    }

    public override async ValueTask DisposeAsync()
    {
        contentSearch?.Cancel();

        await base.DisposeAsync();
    }
}

/// <summary>A group as the side panel shows it: its items, all or its first few, and whether it is open, when it folds at all.</summary>
internal sealed record ShownGroup(string Title, int Count, IReadOnlyList<SectionListItem> Items, bool? IsOpen, bool IsElsewhere = false);

/// <summary>A group of the side panel, under its title; a group without items isn't listed.</summary>
public sealed record SectionListGroup(string Title, IReadOnlyList<SectionListItem> Items);

/// <summary>
/// An item of the side panel: its title, written as it reads in its own direction, a short line under it, its icon and the
/// tone that colors the icon (primary, secondary, tertiary, info, success or warning), what else a search finds it by, and
/// a count it carries, such as what a task waits for, and what to ask the agent to delete it, where it can be.
/// </summary>
public sealed record SectionListItem(string Key, string Title, string? Meta, string IconName, string Href, string? Tone = null, string? SearchText = null, string? Badge = null, string? DeletePrompt = null);
