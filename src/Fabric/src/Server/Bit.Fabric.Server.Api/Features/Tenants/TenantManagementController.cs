using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Server.Api.Features.Tenants;

/// <summary>
/// Lets global admins manage all tenants (See <see cref="TenantController"/> for managing the current tenant).
/// </summary>
[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"),
    Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
    Authorize(Policy = AppFeatures.Management.Tenant_Manage_Global)]
public partial class TenantManagementController : AppControllerBase, ITenantManagementController
{
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    [AutoInject] private StatusPageService statusPages = default!;

    [HttpGet, EnableQuery]
    public IQueryable<TenantDto> Get()
    {
        return DbContext.Tenants
            .Project();
    }

    [HttpGet]
    public async Task<PagedResponse<TenantDto>> GetTenants(ODataQueryOptions<TenantDto> odataQuery, CancellationToken cancellationToken)
    {
        return await Get().ToPagedResponse(odataQuery, cancellationToken);
    }

    [HttpPut]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<TenantDto> Update(TenantDto dto, CancellationToken cancellationToken)
    {
        var entityToUpdate = await DbContext.Tenants.FindAsync([dto.Id], cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.TenantCouldNotBeFound)]);

        var wasActive = entityToUpdate.IsActive;

        dto.Patch(entityToUpdate);

        // You don't have to keep a fallback tenant at all, but before removing this check, decide what an anonymous visitor
        // gets on your own domain (not a tenant's sub domain or custom domain): today that is the fallback tenant.
        if (entityToUpdate.Id == TenantConfiguration.FallbackTenantId && entityToUpdate.IsActive is false)
            throw new BadRequestException().WithData("Reason", "The fallback tenant can't be deactivated.");

        await Validate(entityToUpdate, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        // Its status pages show the team's logo, accent color and website.
        await statusPages.PurgeTeam(entityToUpdate.Id, cancellationToken);

        if (wasActive && entityToUpdate.IsActive is false)
        {
            await KickOutTenantUsers(entityToUpdate.Id, cancellationToken);
        }

        return entityToUpdate.Map();
    }

    /// <summary>
    /// Deactivating a tenant revokes all sessions that are currently signed into it immediately,
    /// while the users' sessions that are signed into other tenants (or none) are left intact.
    /// </summary>
    private async Task KickOutTenantUsers(Guid tenantId, CancellationToken cancellationToken)
    {
        var userSessions = await DbContext.UserSessions.Where(us => us.TenantId == tenantId && us.SignalRConnectionId != null)
                                                       .Select(us => new { us.Id, us.SignalRConnectionId })
                                                       .ToListAsync(cancellationToken);

        await DbContext.UserSessions.Where(us => us.TenantId == tenantId).ExecuteDeleteAsync(cancellationToken);

        // Check out AppHub's comments for more info.
        await appHubContext.Clients.PublishSessionRevoked(userSessions.Select(us => (us.Id, us.SignalRConnectionId!)), cancellationToken);
    }

    private async Task Validate(Tenant tenant, CancellationToken cancellationToken)
    {
        tenant.AccentColor = string.IsNullOrWhiteSpace(tenant.AccentColor) ? null : tenant.AccentColor.Trim().ToLowerInvariant();
        tenant.WebsiteUrl = string.IsNullOrWhiteSpace(tenant.WebsiteUrl) ? null : tenant.WebsiteUrl.Trim();

        var entry = DbContext.Entry(tenant);

        // Remote validation example: Any errors thrown here will be displayed in the client's edit form component.
        if ((entry.State is EntityState.Added || entry.Property(t => t.Name).IsModified)
            && await DbContext.Tenants.AnyAsync(t => t.Id != tenant.Id && t.Name == tenant.Name, cancellationToken))
            throw new ResourceValidationException((nameof(TenantDto.Name), [Localizer[nameof(AppStrings.DuplicateTenantName), tenant.Name!]]));
    }
}
