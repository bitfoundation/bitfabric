namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>Tells the admins of a closed tenant again that its deletion is near, and deletes it once its time is up (See <see cref="TenantClosing"/>).</summary>
public partial class ClosedTenantsJobRunner
{
    public const string RecurringJobId = nameof(ClosedTenantsJobRunner);

    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private TenantClosing tenantClosing = default!;
    [AutoInject] private ILogger<ClosedTenantsJobRunner> logger = default!;

    public async Task RemindAndDelete(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var remindUntil = now + TenantClosing.ReminderBeforeDeletion;

        var tenantIds = await dbContext.Tenants
            .Where(tenant => tenant.DeletionOn != null && (tenant.DeletionOn <= now || (tenant.DeletionOn <= remindUntil && tenant.DeletionReminderSentOn == null)))
            .Select(tenant => tenant.Id)
            .ToArrayAsync(cancellationToken);

        foreach (var tenantId in tenantIds)
        {
            try
            {
                // Read again: it may have been opened meanwhile.
                if (await dbContext.Tenants.FirstOrDefaultAsync(tenant => tenant.Id == tenantId && tenant.DeletionOn != null, cancellationToken) is not { } tenant)
                    continue;

                if (tenant.DeletionOn <= now)
                {
                    await tenantClosing.Delete(tenant, cancellationToken);

                    logger.LogInformation("Deleted tenant {TenantId}, closed until now.", tenantId);
                }
                else
                {
                    await tenantClosing.RemindAdmins(tenant, cancellationToken);
                }
            }
            catch (Exception exception) when (cancellationToken.IsCancellationRequested is false)
            {
                // The others don't wait for it, and the next run goes on with it.
                logger.LogError(exception, "Could not delete the closed tenant {TenantId}, or remind its admins.", tenantId);
            }

            dbContext.ChangeTracker.Clear();
        }
    }
}
