namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// Looks up the TXT record of every verified domain again. A domain that expired or was sold is somebody else's by then,
/// and would otherwise stay as trusted as a <c>TrustedOrigins</c> entry (See <see cref="TenantDomains.CheckAgain"/>).
/// </summary>
public partial class TenantDomainsCheckJobRunner
{
    public const string RecurringJobId = nameof(TenantDomainsCheckJobRunner);

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TenantDomains tenantDomains = default!;
    [AutoInject] private ILogger<TenantDomainsCheckJobRunner> logger = default!;

    public async Task CheckDomains(CancellationToken cancellationToken)
    {
        var tenantIds = await dbContext.Tenants
            .Where(tenant => tenant.DomainVerifiedOn != null)
            .Select(tenant => tenant.Id)
            .ToArrayAsync(cancellationToken);

        foreach (var tenantId in tenantIds)
        {
            try
            {
                if (await dbContext.Tenants.FirstOrDefaultAsync(tenant => tenant.Id == tenantId && tenant.DomainVerifiedOn != null, cancellationToken) is { } tenant)
                {
                    await tenantDomains.CheckAgain(tenant, cancellationToken);
                }
            }
            catch (Exception exception) when (cancellationToken.IsCancellationRequested is false)
            {
                // One domain's DNS error, or its tenant saved meanwhile, keeps no other from being checked. The next run looks again.
                logger.LogWarning(exception, "Could not check the domain of tenant {TenantId} again.", tenantId);
            }

            dbContext.ChangeTracker.Clear();
        }
    }
}
