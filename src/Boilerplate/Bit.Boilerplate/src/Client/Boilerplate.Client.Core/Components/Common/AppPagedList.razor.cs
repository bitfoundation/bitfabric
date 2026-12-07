namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// A list of rows that grow over time, such as users: it loads <see cref="PageSize"/> rows at a time from the server as
/// the end scrolls into view, and searches on the server too. With <see cref="Selectable"/> it is a listbox the arrow
/// keys, Home and End move through, selecting as they go, for a list beside the details of the row it selects.
/// </summary>
public partial class AppPagedList<TItem> where TItem : class
{
    /// <summary>Loads one page of rows, filtered by the text in the search box.</summary>
    [Parameter, EditorRequired] public Func<AppPagedListRequest, Task<PagedResponse<TItem>>> Load { get; set; } = default!;

    [Parameter, EditorRequired] public Func<TItem, string> KeySelector { get; set; } = default!;

    [Parameter, EditorRequired] public RenderFragment<TItem> RowTemplate { get; set; } = default!;

    /// <summary>Shown next to the search box, such as a refresh or an add button.</summary>
    [Parameter] public RenderFragment? ToolbarContent { get; set; }

    /// <summary>Shown under the search box once the first page has loaded, with the number of matching rows.</summary>
    [Parameter] public RenderFragment<long>? CountTemplate { get; set; }

    [Parameter] public string? SearchPlaceholder { get; set; }

    [Parameter] public string? AriaLabel { get; set; }

    [Parameter] public string? EmptyText { get; set; }

    [Parameter] public string EmptyIconName { get; set; } = BitIconName.People;

    [Parameter] public bool Selectable { get; set; }

    /// <summary>Ctrl+F (⌘F on a Mac) focuses the search box, which searches every row, not only the ones loaded.</summary>
    [Parameter] public bool SearchShortcut { get; set; }

    [Parameter] public TItem? SelectedItem { get; set; }

    [Parameter] public EventCallback<TItem?> SelectedItemChanged { get; set; }

    [Parameter] public int PageSize { get; set; } = 30;

    [Parameter] public string? Class { get; set; }


    private long? totalCount;
    private string? activeKey;
    private string? searchText;
    private ElementReference itemsElement;
    private BitSearchBox searchBox = default!;
    private BitBasicList<TItem> list = default!;
    private readonly List<TItem> loadedItems = [];
    private readonly Dictionary<string, ElementReference> rowElements = [];
    private BitBasicListItemsProvider<TItem> itemsProvider = default!;

    // The circuit's own Keyboard: on Blazor Server one from the component's ScopedServices never reaches the browser.
    // Its shortcuts are released with the component (See DisposeAsync).
    [AutoInject] private Keyboard keyboard = default!;
    private readonly List<ButilSubscription> shortcuts = [];

    /// <summary>The rows loaded so far, in their order.</summary>
    public IReadOnlyList<TItem> Items => loadedItems;

    protected override async Task OnInitAsync()
    {
        itemsProvider = ProvideItems;

        await base.OnInitAsync();
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        if (SearchShortcut)
        {
            shortcuts.Add(await keyboard.Subscribe(ButilKeyCodes.KeyF, FocusSearchBox, ButilModifiers.Ctrl));
            shortcuts.Add(await keyboard.Subscribe(ButilKeyCodes.KeyF, FocusSearchBox, ButilModifiers.Meta));
        }

        if (Selectable)
        {
            // The rows sit in a listbox, which would otherwise make the shortcuts stand aside for the very keys they handle.
            KeyboardShortcutOptions Options(bool repeat) => new() { Repeat = repeat, IgnoreWhenEditable = false };

            shortcuts.Add(await keyboard.SubscribeOn(itemsElement, ButilKeyCodes.ArrowDown, () => MoveBy(1), Options(repeat: true)));
            shortcuts.Add(await keyboard.SubscribeOn(itemsElement, ButilKeyCodes.ArrowUp, () => MoveBy(-1), Options(repeat: true)));
            shortcuts.Add(await keyboard.SubscribeOn(itemsElement, ButilKeyCodes.Home, () => MoveTo(0), Options(repeat: false)));
            shortcuts.Add(await keyboard.SubscribeOn(itemsElement, ButilKeyCodes.End, () => MoveTo(loadedItems.Count - 1), Options(repeat: false)));
        }
    }

    /// <summary>Loads the list again from its first page, keeping the search text.</summary>
    public async Task RefreshAsync()
    {
        await list.RefreshDataAsync();
    }

    private async ValueTask<BitBasicListItemsProviderResult<TItem>> ProvideItems(BitBasicListItemsProviderRequest<TItem?> request)
    {
        try
        {
            var page = await Load(new(searchText?.Trim(), request.StartIndex, request.Count, request.CancellationToken));

            // The list drops the rows of a load another took the place of, so they don't join the ones the keys move through.
            request.CancellationToken.ThrowIfCancellationRequested();

            if (request.StartIndex == 0)
            {
                loadedItems.Clear();
                rowElements.Clear();
            }

            loadedItems.AddRange(page.Items);
            totalCount = page.TotalCount;

            return BitBasicListItemsProviderResult.From(page.Items, (int)page.TotalCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested)
        {
            // A newer load took its place, or the list is gone. The app's HTTP pipeline reports a cancelled request as a
            // TransientException, which the list would let through to the page's error boundary, so it goes back as the
            // cancellation it is.
            throw new OperationCanceledException(request.CancellationToken);
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp);

            if (request.StartIndex == 0)
            {
                // The rows of the last search are no longer on screen, so the keys mustn't reach them.
                loadedItems.Clear();
                rowElements.Clear();
                totalCount = null;
            }

            return BitBasicListItemsProviderResult.From<TItem>([], loadedItems.Count);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private bool IsSelected(TItem item) => SelectedItem is not null && KeySelector(SelectedItem) == KeySelector(item);

    /// <summary>One row is in the tab order: the selected one, else the one last focused, else the first.</summary>
    private bool IsFocusTarget(string key)
    {
        var target = SelectedItem is not null && rowElements.ContainsKey(KeySelector(SelectedItem)) ? KeySelector(SelectedItem)
                   : activeKey is not null && rowElements.ContainsKey(activeKey) ? activeKey
                   : loadedItems.Count > 0 ? KeySelector(loadedItems[0])
                   : null;

        return target == key;
    }

    private async Task Select(TItem item)
    {
        activeKey = KeySelector(item);
        SelectedItem = item;
        await SelectedItemChanged.InvokeAsync(item);
    }

    private void MoveBy(int offset)
    {
        var current = loadedItems.FindIndex(i => KeySelector(i) == activeKey);
        MoveTo(current < 0 ? 0 : current + offset);
    }

    private void MoveTo(int index)
    {
        if (loadedItems.Count == 0) return;

        index = Math.Clamp(index, 0, loadedItems.Count - 1);
        var item = loadedItems[index];

        InvokeAsync(async () =>
        {
            await Select(item);
            StateHasChanged();
            // Focusing the row scrolls it into view, and once the last loaded row is in view the next page loads.
            if (rowElements.TryGetValue(KeySelector(item), out var element))
            {
                await element.FocusAsync();
            }
        });
    }

    private void FocusSearchBox()
    {
        InvokeAsync(() => searchBox.FocusAsync());
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        foreach (var shortcut in shortcuts)
        {
            try
            {
                await shortcut.DisposeAsync();
            }
            catch (JSDisconnectedException) { } // The tab is gone, and its listeners with it.
        }

        await base.DisposeAsync(disposing);
    }
}

/// <param name="Search">The trimmed text of the search box, or null.</param>
public record AppPagedListRequest(string? Search, int Skip, int Take, CancellationToken CancellationToken)
{
    /// <summary>
    /// The OData query of this page: ordered by <paramref name="orderBy"/>, and when there is a search text, only the rows
    /// where one of <paramref name="searchFields"/> contains it, case aside.
    /// </summary>
    public string ToODataQuery(string orderBy, params string[] searchFields)
    {
        var query = new ODataQuery { Top = Take, Skip = Skip, OrderBy = orderBy };

        if (string.IsNullOrWhiteSpace(Search) is false)
        {
            var text = Search.ToLowerInvariant().Replace("'", "''");
            query.Filter = string.Join(" or ", searchFields.Select(f => $"contains(tolower({f}),'{text}')"));
        }

        return query.ToString()!;
    }
}
