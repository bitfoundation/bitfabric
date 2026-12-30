//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages.Products;

public partial class ProductsPage
{
    private bool isLoading;
    private bool loadFailed;
    private bool canManage;
    private bool canSeeHistory;
    private bool isSmallScreen;
    private bool isHistoryOpen;
    private bool isDeleteDialogOpen;
    private ProductDto? deletingProduct;
    private ProductDto? historyProduct;

    private BitDataGrid<ProductDto>? dataGrid;


    [AutoInject] IProductController productController = default!;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        var user = (await AuthenticationStateTask).User;

        (canManage, canSeeHistory) = await (AuthorizationService.IsAuthorized(user, AppFeatures.AdminPanel.ProductCatalog_Manage),
            AuthorizationService.IsAuthorized(user, AppFeatures.Management.Audit_View));
    }

    private async Task<BitDataGridReadResult<ProductDto>> LoadProducts(BitDataGridReadRequest req)
    {
        isLoading = true;
        StateHasChanged();

        try
        {
            var query = new ODataQuery
            {
                Top = req.Take, // null when exporting (CSV/Excel) so the server returns every matching row.
                Skip = req.Skip,
                OrderBy = req.Sorts.Count > 0
                    ? string.Join(", ", req.Sorts.Select(s => $"{s.ColumnId} {(s.Direction == BitDataGridSortDirection.Ascending ? "asc" : "desc")}"))
                    : $"{nameof(ProductDto.Name)} asc"
            };

            var filter = string.Join(" and ", req.Filters
                .Where(f => string.IsNullOrWhiteSpace(f.Value?.ToString()) is false)
                .Select(f => $"contains({(f.ColumnId is nameof(ProductDto.CategoryName) ? nameof(ProductDto.CategorySearchText) : nameof(ProductDto.SearchText))},'{f.Value!.ToString()!.ToSearchText().Replace("'", "''")}')"));
            if (string.IsNullOrWhiteSpace(filter) is false)
            {
                query.Filter = filter;
            }

            var queriedRequest = productController.WithQuery(query.ToString());
            var data = await (string.IsNullOrWhiteSpace(req.Search)
                        ? queriedRequest.GetProducts(req.CancellationToken)
                        : queriedRequest.SearchProducts(req.Search, req.CancellationToken));

            loadFailed = false;

            return new BitDataGridReadResult<ProductDto>(data!.Items!, (int)data!.TotalCount);
        }
        catch (Exception) when (req.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = req.Take is not null; // A failed export leaves the rows shown
            ExceptionHandler.Handle(exp, loadFailed ? ExceptionDisplayKind.None : ExceptionDisplayKind.Default);
            return new BitDataGridReadResult<ProductDto>([], 0);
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

    private async Task CreateProduct()
    {
        NavigationManager.NavigateTo(PageUrls.AddOrEditProduct);
    }

    private async Task DeleteProduct()
    {
        if (deletingProduct is null) return;

        try
        {
            await productController.Delete(deletingProduct.Id, deletingProduct.Version, CurrentCancellationToken);

            await RefreshData();
        }
        catch (Exception exp) when (exp is ConflictException or ResourceNotFoundException) // Somebody else changed or deleted it.
        {
            ExceptionHandler.Handle(exp);
            await RefreshData();
        }
        finally
        {
            deletingProduct = null;
        }
    }

    private async Task HandleOnSearch(string value)
    {
        await dataGrid!.SearchAsync(value);
    }

    //#if (brouter == true)
    protected override async ValueTask OnActivated(BrouterRouteActivation activation)
    {
        if (activation.IsFirstActivation is false)
        {
            await RefreshData();
        }
        await base.OnActivated(activation);
    }
    //#endif
}
