using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>The stand-in for the app's <see cref="ITenantManagementController"/>: every tenant of the app, for the All tenants page.</summary>
public sealed class WorkbenchTenantManagementController(WorkbenchScenarioState scenarioState, WorkbenchTenants tenants)
    : WorkbenchQueryStandIn(scenarioState, "tenants"), ITenantManagementController
{
    public Task<PagedResponse<TenantDto>> GetTenants(CancellationToken cancellationToken)
        => Load("list", () => Paged(tenants.All), NoRows<TenantDto>, cancellationToken);

    public Task<TenantDto> Update(TenantDto request, CancellationToken cancellationToken) => Save(() => tenants.Replace(Copy(request)), cancellationToken);

    public Task<TenantDto> VerifyDomain(Guid id, CancellationToken cancellationToken) => Save(() => tenants.VerifyDomain(id), cancellationToken);
}
