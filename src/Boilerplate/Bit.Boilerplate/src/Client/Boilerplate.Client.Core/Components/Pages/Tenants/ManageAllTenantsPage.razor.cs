using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Tenants;

public partial class ManageAllTenantsPage
{
    private bool isLoading;
    private bool loadFailed;
    private AddOrEditTenantModal? modal;
    private TenantDto? tenantToDeactivate;
    private bool isDeactivationDialogOpen;

    private BitDataGrid<TenantDto>? dataGrid;

    [AutoInject] ITenantManagementController tenantManagementController = default!;


    private async Task<BitDataGridReadResult<TenantDto>> LoadTenants(BitDataGridReadRequest req)
    {
        isLoading = true;
        StateHasChanged();

        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                loadFailed = req.Take is not null;
                return new([], 0);
            }

            var query = new ODataQuery
            {
                Top = req.Take, // null when exporting (CSV/Excel) so the server returns every matching row.
                Skip = req.Skip,
                OrderBy = req.Sorts.Count > 0
                    ? string.Join(", ", req.Sorts.Select(s => $"{s.ColumnId} {(s.Direction == BitDataGridSortDirection.Ascending ? "asc" : "desc")}"))
                    : $"{nameof(TenantDto.Name)} asc"
            };

            var filter = string.Join(" and ", req.Filters
                .Where(f => string.IsNullOrWhiteSpace(f.Value?.ToString()) is false)
                .Select(f => $"contains(tolower({f.ColumnId}),'{f.Value!.ToString()!.ToLower().Replace("'", "''")}')"));
            if (string.IsNullOrWhiteSpace(filter) is false)
            {
                query.Filter = filter;
            }

            var data = await tenantManagementController.WithQuery(query.ToString())
                                                       .GetTenants(req.CancellationToken);

            loadFailed = false;

            return new BitDataGridReadResult<TenantDto>(data!.Items!, (int)data!.TotalCount);
        }
        catch (Exception) when (req.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = req.Take is not null; // A failed export leaves the rows shown
            ExceptionHandler.Handle(exp, loadFailed ? ExceptionDisplayKind.None : ExceptionDisplayKind.Default);
            return new BitDataGridReadResult<TenantDto>([], 0);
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

    private async Task CreateTenant()
    {
        await modal!.ShowModal(new TenantDto());
    }

    private async Task EditTenant(TenantDto tenant)
    {
        await modal!.ShowModal(tenant);
    }

    private async Task ConfirmDeactivation(TenantDto tenant)
    {
        tenantToDeactivate = tenant;
        isDeactivationDialogOpen = true;
    }

    private async Task ToggleIsActive(TenantDto tenant)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        try
        {
            tenant.IsActive = tenant.IsActive is false;

            await tenantManagementController.Update(tenant, CurrentCancellationToken);
        }
        catch (KnownException exp)
        {
            SnackBarService.Error(exp.Message);
        }
        finally
        {
            await RefreshData();
        }
    }
}
