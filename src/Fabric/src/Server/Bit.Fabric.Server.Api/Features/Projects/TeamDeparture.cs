using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Hangfire;

namespace Bit.Fabric.Server.Api.Features.Projects;

/// <summary>
/// What someone leaving a team, being removed or kicked out of it, or deleting their account takes with them
/// (bitfabric-internal/specs/monitoring.md, Leaving a Team ends its alerts): every alert route that reaches them on the
/// team's projects, on every channel. The routes of a project nobody else hears about go to an admin of the team instead.
/// Called inside the transaction that ends the membership, whose SaveChanges saves both, and the activity log records each
/// route that went or changed.
/// </summary>
public partial class TeamDeparture(AppDbContext dbContext, IBackgroundJobClient backgroundJobClient)
{
    public async Task Leave(Guid tenantId, Guid userId, CancellationToken cancellationToken)
    {
        var routes = await RoutesOf(userId).Where(route => route.TenantId == tenantId).ToListAsync(cancellationToken);

        dbContext.ProjectAlertRoutes.RemoveRange(routes.Except(await HandOverLastRoutes(tenantId, userId, routes, cancellationToken)));
    }

    /// <summary>Leaves every team, for an account that is being deleted: the routes that stay its own go with its row.</summary>
    public async Task LeaveAll(Guid userId, CancellationToken cancellationToken)
    {
        foreach (var routes in (await RoutesOf(userId).ToListAsync(cancellationToken)).GroupBy(route => route.TenantId))
        {
            foreach (var route in await HandOverLastRoutes(routes.Key, userId, [.. routes], cancellationToken))
            {
                // The activity log keeps no name of a deleted account.
                dbContext.Entry(route).Property(r => r.UserId).OriginalValue = null;
            }
        }
    }

    private IQueryable<ProjectAlertRoute> RoutesOf(Guid userId)
        => dbContext.ProjectAlertRoutes.IgnoreQueryFilters().Include(route => route.Monitoring).Where(route => route.UserId == userId);

    /// <returns>The routes that are an admin's now.</returns>
    private async Task<List<ProjectAlertRoute>> HandOverLastRoutes(Guid tenantId, Guid userId, List<ProjectAlertRoute> routes, CancellationToken cancellationToken)
    {
        var heardByOthers = await dbContext.ProjectAlertRoutes.IgnoreQueryFilters()
            .Where(route => route.TenantId == tenantId && route.UserId != userId)
            .Select(route => route.MonitoringId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var lastRoutes = routes.Where(route => heardByOthers.Contains(route.MonitoringId) is false).ToList();

        if (lastRoutes.Count is 0)
            return [];

        var admin = await dbContext.TenantMemberships.IgnoreQueryFilters()
            .Where(membership => membership.TenantId == tenantId && membership.UserId != userId
                && membership.AcceptedOn != null && membership.DisabledOn == null && membership.User!.DisabledOn == null
                && dbContext.UserRoles.Any(userRole => userRole.UserId == membership.UserId && userRole.TenantId == tenantId && userRole.Role!.Name == AppRoles.TenantAdmin))
            .OrderBy(membership => membership.AcceptedOn)
            .Select(membership => new
            {
                membership.UserId,
                HasPhone = membership.User!.PhoneNumberConfirmed,
                Culture = dbContext.UserSessions.Where(session => session.UserId == membership.UserId && session.CultureName != null)
                    .OrderByDescending(session => session.RenewedOn ?? session.StartedOn)
                    .Select(session => session.CultureName)
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (admin is null)
            return [];

        foreach (var route in lastRoutes)
        {
            route.UserId = admin.UserId;
            route.Culture = (CultureInfoManager.GetCultureInfo(admin.Culture) ?? CultureInfoManager.DefaultCulture).Name;

            if (route.Channel is ProjectAlertChannel.Sms && admin.HasPhone is false)
            {
                route.Channel = ProjectAlertChannel.Email;
            }
        }

        var whoLeft = await dbContext.Users.Where(user => user.Id == userId).Select(user => user.FullName ?? user.Email ?? user.PhoneNumber ?? user.UserName).FirstOrDefaultAsync(cancellationToken);
        var monitoringIds = lastRoutes.Select(route => route.MonitoringId).Distinct().ToArray();

        // Once the transaction is over: the job tells only of the routes it then finds to be the admin's.
        backgroundJobClient.Schedule<ProjectAlerter>(alerter => alerter.TellNewRecipient(admin.UserId, monitoringIds, whoLeft, default), TimeSpan.FromMinutes(1));

        return lastRoutes;
    }
}
