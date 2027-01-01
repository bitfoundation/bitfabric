using Boilerplate.Shared.Features.Todo;

namespace Boilerplate.Client.Core.Components.Pages;

public partial class TodoPage
{
    [AutoInject] ITodoItemController todoItemController = default!;

    [AutoInject] private Keyboard keyboard = default!;
    private ButilSubscription? searchShortcut;

    private bool isSaving;
    private bool isLoading;
    private bool loadFailed;
    private string? searchText;
    private string? selectedSort;
    private bool isDescendingSort;
    private string? selectedFilter;
    private bool isDeleteDialogOpen;
    private TodoItemDto? deletingTodoItem;
    private string? underEditTodoItemTitle;
    private BitSearchBox searchBox = default!;
    private string newTodoTitle = string.Empty;
    private List<TodoItemDto> allTodoItems = [];
    private List<TodoItemDto> viewTodoItems = [];
    private ElementReference page;
    private BitTextField newTodoInput = default!;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        selectedFilter = nameof(AppStrings.All);
        selectedSort = nameof(AppStrings.Alphabetical);

        await LoadTodoItems();
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        searchShortcut = await keyboard.Subscribe(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Ctrl);

        await base.OnAfterFirstRenderAsync();
    }

    private async Task LoadTodoItems(bool showLoading = true)
    {
        if (showLoading)
        {
            isLoading = true;
        }

        try
        {
            allTodoItems = await todoItemController.Get(CurrentCancellationToken);

            loadFailed = false;
            FilterViewTodoItems();
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = allTodoItems.Count is 0;
            ExceptionHandler.Handle(exp, loadFailed ? ExceptionDisplayKind.None : ExceptionDisplayKind.Default);
        }
        finally
        {
            if (showLoading)
            {
                isLoading = false;
            }
        }
    }

    private void FilterViewTodoItems()
    {
        var items = allTodoItems.Where(TodoItemIsVisible);
        if (isDescendingSort)
        {
            items = items.OrderByDescendingIf(selectedSort == nameof(AppStrings.Alphabetical), t => t.Title!)
                         .OrderByDescendingIf(selectedSort == nameof(AppStrings.Date), t => t.UpdatedAt!);
        }
        else
        {
            items = items.OrderByIf(selectedSort == nameof(AppStrings.Alphabetical), t => t.Title!)
                         .OrderByIf(selectedSort == nameof(AppStrings.Date), t => t.UpdatedAt!);
        }
        viewTodoItems = items.ToList();
    }

    private bool TodoItemIsVisible(TodoItemDto todoItem)
    {
        var condition1 = string.IsNullOrWhiteSpace(searchText) || todoItem.Title!.Contains(searchText!, StringComparison.OrdinalIgnoreCase);

        var condition2 = selectedFilter == nameof(AppStrings.ActiveTodos) ? todoItem.IsDone is false
            : selectedFilter == nameof(AppStrings.Completed) ? todoItem.IsDone
            : true;

        return condition1 && condition2;
    }

    private void SearchTodoItems(string text)
    {
        searchText = text.Trim();

        FilterViewTodoItems();
    }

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

    private void EnterEditMode(TodoItemDto todoItem)
    {
        allTodoItems.ForEach(t => t.IsInEditMode = false);
        underEditTodoItemTitle = todoItem.Title;
        todoItem.IsInEditMode = true;
    }

    private void ExitEditMode(TodoItemDto todoItem)
    {
        todoItem.IsInEditMode = false;
        underEditTodoItemTitle = null;
    }

    private async Task AddTodoItem()
    {
        if (string.IsNullOrWhiteSpace(newTodoTitle)) return;

        var title = newTodoTitle;
        newTodoTitle = ""; // Before the request, so a second Enter adds nothing and what is typed next stays.

        TodoItemDto addedTodoItem;
        try
        {
            addedTodoItem = await todoItemController.Create(new()
            {
                Id = Guid.CreateVersion7().ToString(),
                Title = title
            }, CancellationToken.None); // Leaving the page doesn't take a change back.
        }
        catch
        {
            if (string.IsNullOrWhiteSpace(newTodoTitle)) newTodoTitle = title;
            throw;
        }

        // A load that ended meanwhile already brought it.
        if (allTodoItems.Exists(t => t.Id == addedTodoItem.Id) is false)
        {
            allTodoItems.Add(addedTodoItem);
        }

        FilterViewTodoItems();

        CurrentCancellationToken.ThrowIfCancellationRequested(); // The page may be left by now.
        await newTodoInput.FocusAsync();
    }

    private async Task DeleteTodoItem()
    {
        if (deletingTodoItem is null) return;

        await todoItemController.Delete(deletingTodoItem.Id, CancellationToken.None);

        allTodoItems.Remove(deletingTodoItem);
        viewTodoItems.Remove(deletingTodoItem);

        CurrentCancellationToken.ThrowIfCancellationRequested(); // The page may be left by now.
        await page.FocusAsync(preventScroll: true); // The pressed button is gone, and a field would open a phone's keyboard.
    }

    private async Task SaveTodoItem(TodoItemDto todoItem)
    {
        if (isSaving) return;

        isSaving = true;

        // todoItem is the very instance the list renders, so a rejected save would otherwise leave the row showing
        // a value the server refused - and Cancel only flips IsInEditMode, it does not put the old title back.
        var previousTitle = todoItem.Title;

        try
        {
            todoItem.Title = underEditTodoItemTitle;

            await UpdateTodoItem(todoItem);
        }
        catch
        {
            todoItem.Title = previousTitle;

            // After a conflict the list is a new one, and what the user typed stays in the field.
            if (allTodoItems.Find(t => t.Id == todoItem.Id) is { } shownTodoItem)
            {
                shownTodoItem.IsInEditMode = true;
            }

            throw;
        }
        finally
        {
            isSaving = false;
        }
    }

    private async Task ToggleTodoItem(TodoItemDto todoItem)
    {
        try
        {
            await UpdateTodoItem(todoItem);
        }
        catch
        {
            todoItem.IsDone = !todoItem.IsDone; // The checkbox changed it before it was saved.
            throw;
        }
    }

    private async Task UpdateTodoItem(TodoItemDto todoItem)
    {
        try
        {
            (await todoItemController.Update(todoItem, CancellationToken.None)).Patch(todoItem);
        }
        catch (ConflictException)
        {
            await LoadTodoItems(showLoading: false); // It was changed in another tab or on another device.
            throw;
        }

        todoItem.IsInEditMode = false;

        FilterViewTodoItems();
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        try
        {
            if (searchShortcut is not null)
            {
                await searchShortcut.DisposeAsync();
            }
        }
        catch (JSDisconnectedException) { }

        await base.DisposeAsync(disposing);
    }
}
