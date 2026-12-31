//+:cnd:noEmit
using Boilerplate.Server.Shared;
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
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private TenantProvider tenantProvider = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private ServerSharedSettings serverSharedSettings = default!;
    [AutoInject] private DomainVerification domainVerification = default!;
    [AutoInject] private IdentityEmailService identityEmailService = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] private ILogger<TenantDomains> logger = default!;

    /// <summary>
    /// The hosts the app itself answers on, whose names and zones no tenant may take (See <see cref="ReservedTenantNames"/>).
    /// A request that comes by a tenant's own domain names none of them.
    /// </summary>
    public string?[] GetAppHosts(HttpRequest request)
    {
        Uri[] requestAddresses = [request.GetBaseUrl(), request.GetWebAppUrl()];

        return [.. requestAddresses.Where(address => tenantProvider.IsVerifiedDomain(address) is false).Select(address => address.Host),
                Uri.TryCreate(serverApiSettings.WebAppUrl, UriKind.Absolute, out var webAppUrl) ? webAppUrl.Host : null,
                .. serverSharedSettings.TrustedOrigins.Select(ServerSharedSettings.GetTrustedOriginHost)];
    }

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
        tenant.DomainRecordMissingSince = null;
    }

    /// <summary>
    /// Looks the tenant's TXT record up and, when it holds the tenant's token, makes the domain serve the tenant.
    /// A domain another tenant verified first stays theirs.
    /// </summary>
    public async Task Verify(Tenant tenant, CancellationToken cancellationToken)
    {
        if (tenant.Domain is null || tenant.DomainVerificationToken is null)
            throw new BadRequestException().WithData("Reason", "The tenant has no domain to verify.");

        if (tenant.DomainVerifiedOn is not null && tenant.DomainRecordMissingSince is null)
            return;

        var recordName = TenantDto.DomainVerificationRecordNameOf(tenant.Domain);

        if (await domainVerification.IsVerified(recordName, tenant.DomainVerificationToken, cancellationToken) is false)
            throw new BadRequestException(localizer[nameof(AppStrings.TenantDomainRecordNotFound), recordName]);

        if (await dbContext.Tenants.AnyAsync(t => t.Id != tenant.Id && t.Domain == tenant.Domain && t.DomainVerifiedOn != null, cancellationToken))
            throw new ResourceValidationException((nameof(TenantDto.Domain), [localizer[nameof(AppStrings.DuplicateTenantDomain), tenant.Domain]]));

        tenant.DomainVerifiedOn ??= timeProvider.GetUtcNow();
        tenant.DomainRecordMissingSince = null;

        await responseCacheService.SaveAndPurgeTenant(tenant, cancellationToken);
    }

    /// <summary>
    /// Looks a verified domain's TXT record up again. The tenant's admins are told the day it is found gone, and the domain
    /// stops serving the tenant only once it has been gone for <see cref="TenantDto.DomainRecordGracePeriod"/>. A DNS error
    /// throws and changes nothing: it doesn't say whether the record is there.
    /// </summary>
    public async Task CheckAgain(Tenant tenant, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        if (await domainVerification.IsVerified(TenantDto.DomainVerificationRecordNameOf(tenant.Domain!), tenant.DomainVerificationToken!, cancellationToken))
        {
            tenant.DomainRecordMissingSince = null;
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        else if (tenant.DomainRecordMissingSince is null)
        {
            tenant.DomainRecordMissingSince = now;
            await TellAdminsRecordIsMissing(tenant, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        else if (now >= tenant.DomainRecordMissingSince + TenantDto.DomainRecordGracePeriod)
        {
            tenant.DomainVerifiedOn = null;
            tenant.DomainRecordMissingSince = null;
            await responseCacheService.SaveAndPurgeTenant(tenant, cancellationToken);

            logger.LogWarning("The domain {Domain} no longer serves tenant {TenantId}: its TXT record is gone.", tenant.Domain, tenant.Id);
        }
    }

    private async Task TellAdminsRecordIsMissing(Tenant tenant, CancellationToken cancellationToken)
    {
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        if (Uri.TryCreate(serverApiSettings.WebAppUrl, UriKind.Absolute, out var webAppUrl) is false)
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#else
        // The web app and the api share an address, so a deployment sets only ServerApiUrl.
        if (Uri.TryCreate(serverApiSettings.WebAppUrl, UriKind.Absolute, out var webAppUrl) is false
            && Uri.TryCreate(serverApiSettings.ServerApiUrl, UriKind.Absolute, out webAppUrl) is false)
        //#endif
        {
            logger.LogWarning("The TXT record of tenant {TenantId}'s domain {Domain} is gone, and its admins got no email about it: {Setting} isn't set.", tenant.Id, tenant.Domain, nameof(ServerApiSettings.WebAppUrl));
            return;
        }

        var admins = await dbContext.Users
            .Where(user => user.EmailConfirmed && user.DisabledOn == null
                        && user.Roles.Any(ur => ur.TenantId == tenant.Id && ur.Role!.Name == AppRoles.TenantAdmin)
                        && user.TenantMemberships.Any(tm => tm.TenantId == tenant.Id && tm.AcceptedOn != null && tm.DisabledOn == null))
            .ToArrayAsync(cancellationToken);

        foreach (var admin in admins)
        {
            await identityEmailService.SendTenantDomainRecordMissing(admin, tenant.DisplayName!, tenant.Domain!, tenant.DomainRecordMissingSince!.Value + TenantDto.DomainRecordGracePeriod, webAppUrl, cancellationToken);
        }
    }
}
