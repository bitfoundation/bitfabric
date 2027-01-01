using System.Reflection;
using Bit.Fabric.Server.Api.Features.Licensing.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Server.Api.Features.Projects.Models;
using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Shared.Features.Audit;
using FluentStorage.Storage;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Bit.Fabric.Server.Api.Features.Tenants;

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
    [AutoInject] private ProjectIcons projectIcons = default!;
    [AutoInject] private StatusPageService statusPages = default!;
    [AutoInject] private MonitoringOAuthClient monitoringOAuthClient = default!;
    [AutoInject] private CloudflareCustomHostnames customHostnames = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private ServerApiSettings serverApiSettings = default!;
    [AutoInject] private IdentityEmailService identityEmailService = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;
    [AutoInject] private IHubContext<AppHub> appHubContext = default!;
    [AutoInject] private ILogger<TenantClosing> logger = default!;

    /// <param name="closedBy">The session it is closed from, which goes on in the user's next tenant, or in none.</param>
    /// <param name="webAppUrl">Where the emails lead when <see cref="ServerApiSettings.WebAppUrl"/> isn't set.</param>
    public async Task Close(Tenant tenant, (Guid UserId, Guid SessionId) closedBy, TimeSpan closingPeriod, Uri webAppUrl, CancellationToken cancellationToken)
    {
        tenant.IsActive = false;
        tenant.DeletionOn = timeProvider.GetUtcNow() + closingPeriod;

        await dbContext.SaveChangesAsync(cancellationToken);

        // From here on the tenant is closed, whether or not the caller waits for the rest.
        cancellationToken = CancellationToken.None;

        await statusPages.PurgeTeam(tenant.Id, cancellationToken);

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

        await dbContext.SaveChangesAsync(cancellationToken);
        await statusPages.PurgeTeam(tenant.Id, cancellationToken);
    }

    /// <summary>
    /// Ends every session that is signed into the tenant, while the users' sessions that are signed into other tenants (or
    /// none) are left intact.
    /// </summary>
    public async Task SignEveryoneOut(Guid tenantId, CancellationToken cancellationToken)
    {
        var userSessionIds = await dbContext.UserSessions.Where(us => us.TenantId == tenantId)
                                                         .Select(us => us.Id)
                                                         .ToListAsync(cancellationToken);

        await dbContext.UserSessions.Where(us => us.TenantId == tenantId).ExecuteDeleteAsync(cancellationToken);

        // Check out AppHub's comments for more info.
        await appHubContext.Clients.PublishSessionRevoked(userSessionIds, cancellationToken);
    }

    public async Task RemindAdmins(Tenant tenant, CancellationToken cancellationToken)
    {
        tenant.DeletionReminderSentOn = timeProvider.GetUtcNow();
        await dbContext.SaveChangesAsync(cancellationToken);

        await TellAdmins(tenant, isReminder: true, webAppUrl: null, cancellationToken);
    }

    /// <summary>
    /// Deletes the tenant and every row of every table with a TenantId but its licenses', its logo and its projects' icons, and
    /// leaves one row about it in the activity log. A license's record stays as long as the Terms say, with the project it is
    /// for and the name of the team that holds it. A run that stops half way is finished by the next one: the tenant's own row
    /// goes last.
    /// </summary>
    public async Task Delete(Tenant tenant, CancellationToken cancellationToken)
    {
        await Disconnect(tenant.Id, cancellationToken);

        // What the log says of a person's own account, such as a sign-in, stays theirs.
        await dbContext.AuditEntries
            .Where(entry => entry.TenantId == tenant.Id && entry.ItemType == AuditItemType.Account)
            .ExecuteUpdateAsync(entry => entry.SetProperty(e => e.TenantId, (Guid?)null), cancellationToken);

        foreach (var entityType in GetTenantsEntityTypes(dbContext.Model).Where(entityType => entityType.ClrType != typeof(IssuedLicense) && entityType.ClrType != typeof(Project)))
        {
            await (Task)typeof(TenantClosing)
                .GetMethod(nameof(DeleteRows), BindingFlags.NonPublic | BindingFlags.Instance)!
                .MakeGenericMethod(entityType.ClrType)
                .Invoke(this, [tenant.Id, cancellationToken])!;
        }

        await dbContext.Projects.IgnoreQueryFilters()
            .Where(project => project.TenantId == tenant.Id && project.Licenses.Count == 0)
            .ExecuteDeleteAsync(cancellationToken);

        if (tenant.LogoId is { } logoId)
        {
            await DeleteLogo(logoId, cancellationToken);
        }

        if (await dbContext.IssuedLicenses.IgnoreQueryFilters().AnyAsync(license => license.TenantId == tenant.Id, cancellationToken))
        {
            dbContext.Audit(AuditAction.Deleted, AuditItemType.Tenant, tenant.Id.ToString(), tenant.DisplayName).TenantId = null;
            // Past the activity log, which would write the change into the team's own.
            await dbContext.Tenants.Where(t => t.Id == tenant.Id).ExecuteUpdateAsync(setters => setters
                .SetProperty(t => t.IsActive, false)
                .SetProperty(t => t.LogoId, (Guid?)null)
                .SetProperty(t => t.AccentColor, (string?)null)
                .SetProperty(t => t.WebsiteUrl, (string?)null)
                .SetProperty(t => t.DeletionOn, (DateTimeOffset?)null)
                .SetProperty(t => t.DeletionReminderSentOn, (DateTimeOffset?)null), cancellationToken);
        }
        else
        {
            dbContext.Tenants.Remove(tenant);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Ends what others hold for the team: the approvals its projects' apps gave bit Fabric, and its status pages' own host names.</summary>
    private async Task Disconnect(Guid tenantId, CancellationToken cancellationToken)
    {
        foreach (var connection in await dbContext.ProjectConnections.IgnoreQueryFilters().AsNoTracking().Where(connection => connection.TenantId == tenantId).ToArrayAsync(cancellationToken))
        {
            monitoringOAuthClient.HandBack(connection);
            await dbContext.ProjectConnections.IgnoreQueryFilters().Where(row => row.MonitoringId == connection.MonitoringId).ExecuteDeleteAsync(cancellationToken);
        }

        if (customHostnames.IsConfigured)
        {
            foreach (var hostnameId in await dbContext.StatusPages.IgnoreQueryFilters().Where(page => page.TenantId == tenantId && page.CustomHostnameId != null).Select(page => page.CustomHostnameId!).ToArrayAsync(cancellationToken))
            {
                await customHostnames.Delete(hostnameId, cancellationToken);
            }
        }

        foreach (var iconId in await dbContext.Monitorings.IgnoreQueryFilters().Where(monitoring => monitoring.TenantId == tenantId && monitoring.IconId != null).Select(monitoring => monitoring.IconId).ToArrayAsync(cancellationToken))
        {
            await projectIcons.Remove(iconId, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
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
        var logos = dbContext.Attachments.Where(att => att.Id == logoId && att.Kind == AttachmentKind.TeamLogo);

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
