using Boilerplate.Server.Api.Features.Identity.Services;
using Boilerplate.Shared.Features.Tenants.Dtos;

namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// A tenant's custom domain serves it only once its owner proved it is theirs with a TXT record (See <see cref="Tenant.DomainVerifiedOn"/>),
/// for TenantController (the current tenant) and TenantManagementController (any tenant, for global admins).
/// </summary>
public partial class TenantDomains
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private IFusionCache fusionCache = default!;
    [AutoInject] private DomainVerification domainVerification = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;

    /// <summary>
    /// A new or changed domain gets a new token and waits for its TXT record again; a removed one takes its token along.
    /// Call it once the domain is normalized, before saving.
    /// </summary>
    public void OnDomainSaved(Tenant tenant)
    {
        var entry = dbContext.Entry(tenant);

        if (entry.State is not EntityState.Added && entry.Property(t => t.Domain).IsModified is false)
            return;

        tenant.DomainVerificationToken = tenant.Domain is null ? null : DomainVerification.NewToken();
        tenant.DomainVerifiedOn = null;
    }

    /// <summary>
    /// Looks the tenant's TXT record up and, when it holds the tenant's token, makes the domain serve the tenant.
    /// A domain another tenant verified first stays theirs.
    /// </summary>
    public async Task Verify(Tenant tenant, CancellationToken cancellationToken)
    {
        if (tenant.Domain is null || tenant.DomainVerificationToken is null)
            throw new BadRequestException().WithData("Reason", "The tenant has no domain to verify.");

        if (tenant.DomainVerifiedOn is not null)
            return;

        var recordName = TenantDto.DomainVerificationRecordNameOf(tenant.Domain);

        if (await domainVerification.IsVerified(recordName, tenant.DomainVerificationToken, cancellationToken) is false)
            throw new BadRequestException(localizer[nameof(AppStrings.TenantDomainRecordNotFound), recordName]);

        if (await dbContext.Tenants.AnyAsync(t => t.Id != tenant.Id && t.Domain == tenant.Domain && t.DomainVerifiedOn != null, cancellationToken))
            throw new ResourceValidationException((nameof(TenantDto.Domain), [localizer[nameof(AppStrings.DuplicateTenantDomain), tenant.Domain]]));

        tenant.DomainVerifiedOn = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);

        await fusionCache.RemoveAsync(TenantProvider.TENANTS_CACHE_KEY, token: cancellationToken);

        await responseCacheService.PurgeTenantResponses(tenant);
    }
}
