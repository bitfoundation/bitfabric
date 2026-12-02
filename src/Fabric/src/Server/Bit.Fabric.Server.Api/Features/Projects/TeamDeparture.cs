namespace Bit.Fabric.Server.Api.Features.Projects;

/// <summary>
/// What someone leaving a team, or being removed or kicked out of it, takes with them (bitfabric-internal/specs/
/// monitoring.md, Leaving a Team ends its alerts): every alert route that reaches them on the team's projects, on every
/// channel. Called inside the transaction that ends the membership, so both go or neither does.
/// </summary>
public partial class TeamDeparture(AppDbContext dbContext)
{
    public async Task Leave(Guid tenantId, Guid userId, CancellationToken cancellationToken)
    {
        await dbContext.ProjectAlertRoutes.IgnoreQueryFilters()
            .Where(route => route.TenantId == tenantId && route.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
