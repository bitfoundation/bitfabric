using System.Diagnostics;
using Bit.Bsync;
using Boilerplate.Shared.Features.Todo;
using Boilerplate.Client.Core.Infrastructure.Services.OfflineSync;

namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>
/// The to-do items this device keeps. Every change is saved here first and synced in the background, so the list works the
/// same with and without internet.
/// </summary>
public partial class OfflineTodoList
{
    [AutoInject] private Keyboard keyboard = default!;
    [AutoInject] private OfflineDb offlineDb = default!;
    [AutoInject] private ImageEditorService imageEditorService = default!;

    private bool openFailed;
    private OfflineAccount? account;
    private IDisposable? changes;
    private ButilSubscription[] searchShortcuts = [];

    private bool isRefreshing;
    private bool isRefreshAsked;
    private bool isFirstSyncOver;
    private BsyncStatus status = BsyncStatus.Starting;
    private List<OfflineTodoItemDto> allTodoItems = [];
    private List<OfflineTodoItemDto> viewTodoItems = [];
    private HashSet<string> rejectedTodoItemIds = [];
    private Dictionary<string, BsyncDocumentConflict<OfflineTodoItemDto>> conflicts = [];

    private string? searchText;
    private bool isDescendingSort;
    private BitSearchBox searchBox = default!;
    private string? selectedFilter = nameof(AppStrings.All);
    private string? selectedSort = nameof(AppStrings.Alphabetical);

    private ElementReference page;

    private string? editingTitle;
    private string? titleBeforeEditing;
    private string? editingTodoItemId;
    private HashSet<string> removedPhotoIds = [];

    private bool isDeleteDialogOpen;
    private OfflineTodoItemDto? deletingTodoItem;

    private string? photosTodoItemId;
    private string? addingPhotosToId;
    private bool isPhotoViewerOpen;
    private BitFileInput photosInput = default!;
    private (string? Url, string? FileName) viewedPhoto;

    private bool keepsMyTitle;
    private bool isConflictDialogOpen;
    private BsyncDocumentConflict<OfflineTodoItemDto>? resolvingConflict;

    private bool IsOffline => status.State is BsyncState.Offline;

    private string SyncIcon => status switch
    {
        { Conflicts: > 0 } or { Rejected: > 0 } or { State: BsyncState.AttentionRequired or BsyncState.Stopped } => BitIconName.Warning,
        { State: BsyncState.Offline } => BitIconName.CloudNotSynced,
        { State: BsyncState.Starting or BsyncState.Syncing } or { Pending: > 0 } => BitIconName.Sync,
        _ => BitIconName.CheckMark
    };

    private string SyncText => status switch
    {
        { Conflicts: > 0 } or { Rejected: > 0 } => Localizer[nameof(AppStrings.OfflineTodoNeedsDecision)],
        { State: BsyncState.AttentionRequired or BsyncState.Stopped } => Localizer[nameof(AppStrings.OfflineTodoSyncFailed)],
        { State: BsyncState.Offline } => Localizer[nameof(AppStrings.OfflineTodoOffline)],
        { State: BsyncState.Starting or BsyncState.Syncing } or { Pending: > 0 } => Localizer[nameof(AppStrings.OfflineTodoSyncing)],
        _ => Localizer[nameof(AppStrings.OfflineTodoSynced)]
    };

    /// <summary>How many items the tab and the search leave, which a screen reader reads out as it changes.</summary>
    private string? TodosCountText => allTodoItems.Count is 0 ? null
        : viewTodoItems.Count is 1 ? Localizer[nameof(AppStrings.OneTodo)] : Localizer[nameof(AppStrings.TodosCount), viewTodoItems.Count];

    private string EmptyText => string.IsNullOrWhiteSpace(searchText) is false ? Localizer[nameof(AppStrings.NothingMatchesSearch), searchText.Trim()]
        : allTodoItems.Count is 0 ? Localizer[nameof(AppStrings.NoTodos)]
        : selectedFilter == nameof(AppStrings.Active) ? Localizer[nameof(AppStrings.NoActiveTodos)]
        : Localizer[nameof(AppStrings.NoCompletedTodos)];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await Open();
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        searchShortcuts = [await keyboard.Subscribe(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Ctrl),
                           await keyboard.Subscribe(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Meta)];

        await base.OnAfterFirstRenderAsync();
    }

    private async Task Open()
    {
        openFailed = false;

        try
        {
            account = await offlineDb.Open(CurrentCancellationToken);
            CurrentCancellationToken.ThrowIfCancellationRequested(); // The page was left meanwhile, so nothing would end the subscription.
            changes = account.TodoItems.Subscribe(() => _ = InvokeAsync(WrapHandled(Refresh)));

            await Refresh();
        }
        catch (Exception exp) when (account is null)
        {
            openFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None); // The page itself says it.
        }
    }

    private async Task Sync()
    {
        await account!.TodoItems.SyncAsync(BsyncGoal.Complete, budget: TimeSpan.FromSeconds(5), cancellationToken: CurrentCancellationToken);
    }

    /// <summary>Runs after every change of the items and of how sync stands, whoever made it, as the account tells of each.</summary>
    private async Task Refresh()
    {
        isRefreshAsked = true;

        if (isRefreshing) return;

        isRefreshing = true;

        try
        {
            while (isRefreshAsked)
            {
                isRefreshAsked = false;

                var startedAt = Stopwatch.GetTimestamp();
                var todoItems = account!.TodoItems;

                status = todoItems.Status;
                isFirstSyncOver |= status.State is not (BsyncState.Starting or BsyncState.Syncing);
                conflicts = (await todoItems.GetConflictsAsync(cancellationToken: CurrentCancellationToken)).ToDictionary(conflict => conflict.Id);
                allTodoItems = [.. (await account.GetTodoItems(CurrentCancellationToken)).Select(item => conflicts.TryGetValue(item.Id, out var conflict)
                    ? OfflineTodoItemConflicts.Merge(conflict, conflict.Local.Title)
                    : item)];
                rejectedTodoItemIds = [.. (await todoItems.GetIssuesAsync(cancellationToken: CurrentCancellationToken)).Items.Where(issue => issue.Kind is not BsyncIssueKind.Conflict).Select(issue => issue.Id)];
                await TakeBackRefusedDeletions();

                FilterViewTodoItems();
                StateHasChanged();

                // With thousands of items a first sync asks again and again, and the page has to react between two readings.
                await Task.Delay(Stopwatch.GetElapsedTime(startedAt), CurrentCancellationToken);
            }
        }
        finally
        {
            isRefreshing = false;
        }
    }

    /// <summary>An item whose deletion the server refused has no row that could ask what to do, so it comes back.</summary>
    private async Task TakeBackRefusedDeletions()
    {
        foreach (var id in rejectedTodoItemIds.Except(allTodoItems.Select(item => item.Id)).ToArray())
        {
            if (await account!.TodoItems.GetAsync(id, CurrentCancellationToken) is null)
            {
                await account.TodoItems.RevertAsync(id, CurrentCancellationToken);
            }
        }
    }

    private void FilterViewTodoItems()
    {
        var items = allTodoItems.Where(TodoItemIsVisible);
        if (isDescendingSort)
        {
            items = items.OrderByDescendingIf(selectedSort == nameof(AppStrings.Alphabetical), t => t.Title!)
                         .OrderByDescendingIf(selectedSort == nameof(AppStrings.Date), t => t.UpdatedAt);
        }
        else
        {
            items = items.OrderByIf(selectedSort == nameof(AppStrings.Alphabetical), t => t.Title!)
                         .OrderByIf(selectedSort == nameof(AppStrings.Date), t => t.UpdatedAt);
        }
        viewTodoItems = [.. items.OrderByDescending(NeedsDecision)];
    }

    private bool TodoItemIsVisible(OfflineTodoItemDto todoItem)
    {
        var condition1 = string.IsNullOrWhiteSpace(searchText) || todoItem.Title!.Contains(searchText!.Trim(), StringComparison.OrdinalIgnoreCase);

        var condition2 = selectedFilter == nameof(AppStrings.Active) ? todoItem.IsDone is false
            : selectedFilter == nameof(AppStrings.Completed) ? todoItem.IsDone
            : true;

        return condition1 && (condition2 || NeedsDecision(todoItem));
    }

    private bool NeedsDecision(OfflineTodoItemDto todoItem) => conflicts.ContainsKey(todoItem.Id) || rejectedTodoItemIds.Contains(todoItem.Id);

    private void SortTodoItems(string? sort)
    {
        selectedSort = sort;

        FilterViewTodoItems();
    }

    private void FilterTodoItems(string filter)
    {
        selectedFilter = filter;

        FilterViewTodoItems();
    }

    private string GetDate(OfflineTodoItemDto todoItem)
    {
        return TimeZoneService.ToLocalTime(DateTimeOffset.FromUnixTimeMilliseconds(todoItem.UpdatedAt.WallTime)).ToString("g");
    }

    private async Task EnterEditMode(OfflineTodoItemDto todoItem)
    {
        await SaveTodoItem(); // The item that was being edited until now.

        removedPhotoIds = [];
        editingTitle = titleBeforeEditing = todoItem.Title;
        editingTodoItemId = todoItem.Id;
    }

    private async Task ExitEditMode()
    {
        editingTitle = null;
        editingTodoItemId = null;

        await FocusPage();
    }

    /// <summary>For when the pressed button is gone, as focusing a field would open a phone's keyboard.</summary>
    private ValueTask FocusPage() => page.FocusAsync(preventScroll: true);

    private async Task AddTodoItem(string title)
    {
        OfflineTodoItemDto newTodoItem = new() { Title = title };

        await SaveOnDevice(newTodoItem);

        // The Completed tab or a search would hide it, as if it hadn't been added.
        if (TodoItemIsVisible(newTodoItem) is false)
        {
            searchText = null;
            selectedFilter = nameof(AppStrings.All);
        }

        FilterViewTodoItems();
    }

    private async Task DeleteTodoItem()
    {
        if (deletingTodoItem is null) return;

        await account!.TodoItems.DeleteAsync(deletingTodoItem.Id, CurrentCancellationToken);

        await FocusPage();
    }

    private async Task SaveTodoItem()
    {
        if (string.IsNullOrWhiteSpace(editingTitle) || editingTodoItemId is null) return;

        // The user may end this edit or start another one before it's saved.
        var (id, title, removedIds) = (editingTodoItemId, editingTitle, removedPhotoIds);
        var isRenamed = title != titleBeforeEditing;

        // Another device's title arrived since the edit began, and saving would replace it without asking.
        if (isRenamed && conflicts.TryGetValue(id, out var conflict))
        {
            conflict.Local.Title = title;
            await ExitEditMode();
            OpenConflictDialog(conflict);
            return;
        }

        if (isRenamed || removedIds.Count > 0)
        {
            await UpdateTodoItem(id, item =>
            {
                // Another device may have renamed it since, which a title left as it was must not undo.
                if (isRenamed)
                {
                    item.Title = title;
                }

                item.Photos.RemoveAll(photo => removedIds.Contains(photo.Id));
            });
        }

        if (editingTodoItemId == id)
        {
            await ExitEditMode();
        }
    }

    private async Task UpdateTodoItem(string id, Action<OfflineTodoItemDto> update)
    {
        try
        {
            // Read again, as another device's change may have arrived since the list was rendered.
            var todoItem = await account!.TodoItems.GetAsync(id, CurrentCancellationToken)
                ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ToDoItemCouldNotBeFound)]);

            update(todoItem);

            await SaveOnDevice(todoItem);
        }
        catch
        {
            await Refresh(); // Takes back a check mark that wasn't saved.
            throw;
        }
    }

    private async Task SaveOnDevice(OfflineTodoItemDto todoItem)
    {
        try
        {
            await account!.TodoItems.SaveAsync(todoItem, CurrentCancellationToken);
        }
        catch (BsyncLocalStoreUnavailableException exp)
        {
            throw new BadRequestException(Localizer[nameof(AppStrings.OfflineTodoNotSavedOnDevice)], exp);
        }
    }

    private async Task Revert(string id)
    {
        await account!.TodoItems.RevertAsync(id, CurrentCancellationToken);

        await FocusPage();
    }

    private async Task BrowsePhotos(OfflineTodoItemDto todoItem)
    {
        if (addingPhotosToId is not null) return;

        photosTodoItemId = todoItem.Id;

        await photosInput.Browse();
    }

    private async Task AddPhotos(BitFileInputInfo[] files)
    {
        if (files.Length is 0 || photosTodoItemId is null) return;

        addingPhotosToId = photosTodoItemId;

        try
        {
            if (files.FirstOrDefault(file => file.IsValid is false) is { } invalidFile)
                throw new BadRequestException(invalidFile.Message!);

            var photosCount = allTodoItems.Find(item => item.Id == addingPhotosToId)?.Photos.Count ?? 0;

            if (photosCount + files.Length > OfflineTodoItemDto.MaxPhotosCount)
                throw new BadRequestException(Localizer[nameof(AppStrings.OfflineTodoMaxPhotos), OfflineTodoItemDto.MaxPhotosCount]);

            foreach (var file in files)
            {
                await using var stream = await photosInput.OpenReadStreamAsync(file, cancellationToken: CurrentCancellationToken)
                    ?? throw new BadRequestException(Localizer[nameof(AppStrings.OfflineTodoPhotoCouldNotBeOpened), file.Name]);

                var photo = await imageEditorService.Shrink(stream, file.Name, CurrentCancellationToken);

                var savedPhoto = await account!.Files.ImportAsync(new MemoryStream(photo.Content!), photo.FileName!, photo.ContentType!, CurrentCancellationToken);

                await UpdateTodoItem(addingPhotosToId, item => item.Photos.Add(savedPhoto));
            }
        }
        finally
        {
            addingPhotosToId = null;
            photosTodoItemId = null;
            await photosInput.Reset();
        }
    }

    private void ViewPhoto((string Url, string FileName) photo)
    {
        viewedPhoto = photo;
        isPhotoViewerOpen = true;
    }

    private void OpenConflictDialog(BsyncDocumentConflict<OfflineTodoItemDto> conflict)
    {
        resolvingConflict = conflict;
        keepsMyTitle = conflict.Local.UpdatedAt > conflict.Server.UpdatedAt;
        isConflictDialogOpen = true;
    }

    private async Task ResolveConflict()
    {
        if (resolvingConflict is null) return;

        var item = OfflineTodoItemConflicts.Merge(resolvingConflict, keepsMyTitle ? resolvingConflict.Local.Title : resolvingConflict.Server.Title);

        // Not saved when the other device renamed it again meanwhile: the item then asks about the new title.
        await account!.TodoItems.ResolveConflictAsync(item.Id, item, resolvingConflict.Server.UpdatedAt, CurrentCancellationToken);

        await FocusPage();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        changes?.Dispose();

        try
        {
            foreach (var shortcut in searchShortcuts)
            {
                await shortcut.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }

        await base.DisposeAsync(disposing);
    }
}
