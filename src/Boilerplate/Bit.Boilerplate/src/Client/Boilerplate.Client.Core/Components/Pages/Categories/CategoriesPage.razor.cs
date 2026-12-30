//+:cnd:noEmit
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Client.Core.Components.Pages.Categories;

public partial class CategoriesPage
{
    private bool isLoading;
    private bool loadFailed;
    private bool isDeleteDialogOpen;
    private CategoryDto? deletingCategory;
    private AddOrEditCategoryModal? modal;

    private BitDataGrid<CategoryDto>? dataGrid;


    [AutoInject] ICategoryController categoryController = default!;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();
    }


    private async Task<BitDataGridReadResult<CategoryDto>> LoadCategories(BitDataGridReadRequest req)
    {
        isLoading = true;
        StateHasChanged();

        try
        {
            var query = new ODataQuery
            {
                Top = req.Take,
                Skip = req.Skip,
                OrderBy = req.Sorts.Count > 0
                    ? string.Join(", ", req.Sorts.Select(s => $"{s.ColumnId} {(s.Direction == BitDataGridSortDirection.Ascending ? "asc" : "desc")}"))
                    : $"{nameof(CategoryDto.Name)} asc"
            };

            var filter = string.Join(" and ", req.Filters
                .Where(f => string.IsNullOrWhiteSpace(f.Value?.ToString()) is false)
                .Select(f => $"contains({nameof(CategoryDto.SearchText)},'{f.Value!.ToString()!.ToSearchText().Replace("'", "''")}')"));
            if (string.IsNullOrWhiteSpace(filter) is false)
            {
                query.Filter = filter;
            }

            var data = await categoryController.WithQuery(query.ToString())
                                               .GetCategories(req.CancellationToken);

            loadFailed = false;

            return new BitDataGridReadResult<CategoryDto>(data!.Items!, (int)data!.TotalCount);
        }
        catch (Exception) when (req.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = req.Take is not null; // A failed export leaves the rows shown
            ExceptionHandler.Handle(exp, loadFailed ? ExceptionDisplayKind.None : ExceptionDisplayKind.Default);
            return new BitDataGridReadResult<CategoryDto>([], 0);
        }
        finally
        {
            isLoading = false;
            StateHasChanged();
        }
    }

    private async Task RefreshData()
    {
        await dataGrid!.RefreshAsync();
    }

    private async Task CreateCategory()
    {
        await modal!.ShowModal(new CategoryDto());
    }

    private async Task EditCategory(CategoryDto category)
    {
        await modal!.ShowModal(category);
    }

    private async Task DeleteCategory()
    {
        if (deletingCategory is null) return;

        try
        {
            await categoryController.Delete(deletingCategory.Id, deletingCategory.Version, CancellationToken.None); // Leaving the page doesn't take it back.

            await RefreshData();
        }
        catch (KnownException exp)
        {
            SnackBarService.Error(exp.Message);

            if (exp is ConflictException or ResourceNotFoundException) await RefreshData(); // Somebody else changed or deleted it.
        }
        finally
        {
            deletingCategory = null;
        }
    }
}
