using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Fabric.Server.Api.Features.PersonalData;

namespace Bit.Fabric.Server.Api.Features.Tenants;

/// <summary>
/// Which organisations this account belongs to, and whether the invitation was accepted.
/// </summary>
public partial class TenantsPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private Projects.TeamDeparture teamDeparture = default!;

    public string Key => "tenants";

    public int Order => 50;

    // Before the activity log's, which clears the device and IP address of what this one records.
    public int ErasureOrder => 50;

    public string Purpose => "Deciding which organisation's data you can see, and which you have been invited to.";

    public string Retention => "For as long as the membership exists. An account made by an invitation nobody answers is deleted, with the invitation, 30 days after it was created. Leaving an organisation clears the acceptance; deleting your account removes the membership row.";

    public PersonalDataErasure Erasure => PersonalDataErasure.CascadeFromUser;

    public async Task<JsonNode?> Export(Guid userId, CancellationToken cancellationToken)
    {
        var memberships = await dbContext.TenantMemberships
            .AsNoTracking()
            .Where(tenantUser => tenantUser.UserId == userId)
            .OrderBy(tenantUser => tenantUser.AcceptedOn)
            .Select(tenantUser => new
            {
                tenantUser.TenantId,
                TenantTitle = tenantUser.Tenant!.Title,
                // Null while the invitation is still open, or after you left the organisation.
                tenantUser.AcceptedOn,
                tenantUser.LastUsedOn,
                tenantUser.DisabledOn
            })
            .ToArrayAsync(cancellationToken);

        return JsonSerializer.SerializeToNode(memberships, IPersonalDataSource.SerializerOptions);
    }

    public async Task Erase(PersonalDataErasureContext context, CancellationToken cancellationToken)
    {
        dbContext.ChangeTracker.Clear(); // A replayed transaction reads the routes again.

        await teamDeparture.LeaveAll(context.UserId, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
