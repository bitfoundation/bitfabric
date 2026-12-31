//+:cnd:noEmit
using System.Reflection;
using FluentStorage.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Attachments;

namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// Closes a tenant for good. It stops working at once, as a deactivated one does, and one of its admins can open it again
/// until <see cref="Tenant.DeletionOn"/>, when <see cref="ClosedTenantsJobRunner"/> deletes it with everything that is its own.
/// </summary>
public partial class TenantClosing
{
    /// <summary>How long before the deletion its admins are told a second time.</summary>
    public static readonly TimeSpan ReminderBeforeDeletion = TimeSpan.FromDays(3);

    [AutoInject] private IStore blobStorage = default!;
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private IdentityEmailService identityEmailService = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    //#if (signalR == true)
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    //#endif
    [AutoInject] private ILogger<TenantClosing> logger = default!;

    /// <param name="closedBy">The session it is closed from, which goes on in the user's next tenant, or in none.</param>
    /// <param name="webAppUrl">Where the emails lead when <see cref="ServerApiSettings.WebAppUrl"/> isn't set.</param>
    public async Task Close(Tenant tenant, (Guid UserId, Guid SessionId) closedBy, TimeSpan closingPeriod, Uri webAppUrl, CancellationToken cancellationToken)
    {
        tenant.IsActive = false;
        tenant.DeletionOn = timeProvider.GetUtcNow() + closingPeriod;

        await responseCacheService.SaveAndPurgeTenant(tenant, cancellationToken);

        // From here on the tenant is closed, whether or not the caller waits for the rest.
        cancellationToken = CancellationToken.None;

        var nextTenantId = await dbContext.TenantMemberships
            .Where(tm => tm.UserId == closedBy.UserId)
            .SelectTenantToEnter()
            .FirstOrDefaultAsync(cancellationToken);

        await dbContext.UserSessions
            .Where(us => us.Id == closedBy.SessionId && us.TenantId == tenant.Id)
            .ExecuteUpdateAsync(us => us.SetProperty(s => s.TenantId, nextTenantId).SetProperty(s => s.Privileged, false), cancellationToken);

        await SignEveryoneOut(tenant.Id, cancellationToken);

        await TellAdmins(tenant, isReminder: false, webAppUrl, cancellationToken);
    }

    public async Task OpenAgain(Tenant tenant, CancellationToken cancellationToken)
    {
        tenant.IsActive = true;
        tenant.DeletionOn = tenant.DeletionReminderSentOn = null;

        await responseCacheService.SaveAndPurgeTenant(tenant, cancellationToken);
    }

    /// <summary>
    /// Ends every session that is signed into the tenant, while the users' sessions that are signed into other tenants (or
    /// none) are left intact.
    /// </summary>
    public async Task SignEveryoneOut(Guid tenantId, CancellationToken cancellationToken)
    {
        //#if (signalR == true)
        var userSessionIds = await dbContext.UserSessions.Where(us => us.TenantId == tenantId)
                                                         .Select(us => us.Id)
                                                         .ToListAsync(cancellationToken);
        //#endif

        await dbContext.UserSessions.Where(us => us.TenantId == tenantId).ExecuteDeleteAsync(cancellationToken);

        //#if (signalR == true)
        // Check out AppHub's comments for more info.
        await appHubContext.Clients.PublishSessionRevoked(userSessionIds, cancellationToken);
        //#endif
    }

    public async Task RemindAdmins(Tenant tenant, CancellationToken cancellationToken)
    {
        tenant.DeletionReminderSentOn = timeProvider.GetUtcNow();
        await dbContext.SaveChangesAsync(cancellationToken);

        await TellAdmins(tenant, isReminder: true, webAppUrl: null, cancellationToken);
    }

    /// <summary>
    /// Deletes the tenant and every row of every table with a TenantId, its logo and its cached pages, and leaves one row about
    /// it in the activity log. A run that stops half way is finished by the next one: the tenant's own row goes last.
    /// </summary>
    public async Task Delete(Tenant tenant, CancellationToken cancellationToken)
    {
        // What the log says of a person's own account, such as a sign-in, stays theirs.
        await dbContext.AuditEntries
            .Where(entry => entry.TenantId == tenant.Id && entry.ItemType == AuditItemType.Account)
            .ExecuteUpdateAsync(entry => entry.SetProperty(e => e.TenantId, (Guid?)null), cancellationToken);

        foreach (var entityType in GetTenantsEntityTypes(dbContext.Model))
        {
            await (Task)typeof(TenantClosing)
                .GetMethod(nameof(DeleteRows), BindingFlags.NonPublic | BindingFlags.Instance)!
                .MakeGenericMethod(entityType.ClrType)
                .Invoke(this, [tenant.Id, cancellationToken])!;
        }

        //#if (module == "Sales" || module == "Admin")
        // The products' pictures go with AttachmentsRetentionJobRunner's next run, as those of any deleted product.
        //#endif
        if (tenant.LogoId is { } logoId)
        {
            await DeleteLogo(logoId, cancellationToken);
        }

        dbContext.Tenants.Remove(tenant);

        await responseCacheService.SaveAndPurgeTenant(tenant, cancellationToken);
    }

    /// <summary>The entities with a TenantId, each after those that refer to it, whose rows would keep its own from being deleted.</summary>
    public static IReadOnlyList<IEntityType> GetTenantsEntityTypes(IModel model)
    {
        List<IEntityType> ordered = [];
        HashSet<IEntityType> seen = [];

        foreach (var entityType in model.GetEntityTypes())
        {
            Add(entityType);
        }

        return ordered;

        void Add(IEntityType entityType)
        {
            if (entityType.FindProperty(nameof(ITenantAware.TenantId)) is null || seen.Add(entityType) is false)
                return;

            foreach (var foreignKey in entityType.GetReferencingForeignKeys())
            {
                Add(foreignKey.DeclaringEntityType);
            }

            ordered.Add(entityType);
        }
    }

    private async Task DeleteRows<TEntity>(Guid tenantId, CancellationToken cancellationToken)
        where TEntity : class
    {
        await dbContext.Set<TEntity>()
            .IgnoreQueryFilters()
            .Where(row => EF.Property<Guid?>(row, nameof(ITenantAware.TenantId)) == tenantId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    private async Task DeleteLogo(Guid logoId, CancellationToken cancellationToken)
    {
        var logos = dbContext.Attachments.Where(att => att.Id == logoId && att.Kind == AttachmentKind.TenantLogo);

        if (await logos.Select(logo => logo.Path).FirstOrDefaultAsync(cancellationToken) is { } path && await blobStorage.ObjectExists(path, cancellationToken))
        {
            await blobStorage.DeleteSingleObject(path, cancellationToken);
        }

        await logos.ExecuteDeleteAsync(cancellationToken);
        await responseCacheService.PurgeAttachmentCache(logoId);
    }

    private async Task TellAdmins(Tenant tenant, bool isReminder, Uri? webAppUrl, CancellationToken cancellationToken)
    {
        // A tenant's own domain no longer opens the app once it is closed, so the app's own address goes first.
        if (Uri.TryCreate(serverApiSettings.WebAppUrl, UriKind.Absolute, out var configuredWebAppUrl))
        {
            webAppUrl = configuredWebAppUrl;
        }

        if (webAppUrl is null)
        {
            logger.LogWarning("Tenant {TenantId} is about to be deleted, and its admins got no second email about it: {Setting} isn't set.", tenant.Id, nameof(ServerApiSettings.WebAppUrl));
            return;
        }

        var admins = await dbContext.AdminsOf(tenant.Id).Where(user => user.EmailConfirmed).ToArrayAsync(cancellationToken);

        foreach (var admin in admins)
        {
            await identityEmailService.SendTenantClosed(admin, tenant.DisplayName!, tenant.DeletionOn!.Value, isReminder, webAppUrl, cancellationToken);
        }
    }
}
