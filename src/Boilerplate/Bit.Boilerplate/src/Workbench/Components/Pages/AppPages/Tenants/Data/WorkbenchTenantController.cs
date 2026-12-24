using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Tenants.Dtos;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The stand-in for the app's <see cref="ITenantController"/>, which the My tenants page creates, renames and invites
/// through: a tenant created or changed comes back as the server would send it, and an invitation sends nothing.
/// </summary>
public sealed class WorkbenchTenantController(WorkbenchScenarioState scenarioState, IStringLocalizer<WorkbenchStrings> localizer)
    : WorkbenchStandIn(scenarioState, "tenant"), ITenantController
{
    /// <summary>Not a read of a page, so it doesn't follow the view's data state.</summary>
    public Task<TenantDto?> GetCurrentTenant(CancellationToken cancellationToken)
        => Task.FromResult<TenantDto?>(TenantSamples.All(key => localizer[key])[0]);

    /// <summary>Not a read of a page either: the sample tenants keep the app's brand and narrow no feature.</summary>
    public Task<TenantProfileDto> GetProfile(CancellationToken cancellationToken)
        => Task.FromResult(new TenantProfileDto { Id = WorkbenchClaims.TenantId });

    public Task<TenantDto> Create(TenantDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var created = Copy(request);
            created.Id = Guid.NewGuid();
            created.CurrentUserMembershipStatus = TenantMembershipStatus.Member;
            created.Version = 1;
            return created;
        }, cancellationToken);

    public Task<TenantDto> Update(TenantDto request, CancellationToken cancellationToken)
        => Save(() =>
        {
            var updated = Copy(request);
            updated.Version++;
            return updated;
        }, cancellationToken);

    public Task<TenantDto> VerifyDomain(CancellationToken cancellationToken)
        => Save(() =>
        {
            var tenant = TenantSamples.All(key => localizer[key])[0];
            tenant.DomainVerifiedOn = DateTimeOffset.UtcNow;
            return tenant;
        }, cancellationToken);

    public Task InviteUser(InviteUserToTenantRequestDto request, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);
}
