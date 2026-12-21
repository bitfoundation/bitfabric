using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The stand-in for the app's <see cref="ITenantManagementController"/>: every tenant of the app (See TenantSamples), for
/// the All tenants page. What a view changes stays there.
/// </summary>
public sealed class WorkbenchTenantManagementController(WorkbenchScenarioState scenarioState, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchQueryStandIn(scenarioState, "tenants"), ITenantManagementController
{
    private List<TenantDto>? tenants;

    private List<TenantDto> Tenants => tenants ??= TenantSamples.All(key => localizer[key]);

    public Task<PagedResponse<TenantDto>> GetTenants(CancellationToken cancellationToken)
        => Load("list", () => Paged(Tenants), NoRows<TenantDto>, cancellationToken);

    public Task<TenantDto> Update(TenantDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var updated = Copy(request);
            updated.Version++;
            Tenants[Tenants.FindIndex(tenant => tenant.Id == request.Id)] = updated;
            return updated;
        }, cancellationToken);

    public Task<TenantDto> VerifyDomain(Guid id, CancellationToken cancellationToken)
        => Save(() =>
        {
            var tenant = Tenants.Single(tenant => tenant.Id == id);
            tenant.DomainVerifiedOn = DateTimeOffset.UtcNow;
            return tenant;
        }, cancellationToken);
}
