using System.Text.Json;
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Features.PersonalData;

namespace Boilerplate.Server.Api.Features.Tenants;

/// <summary>
/// Which businesses this account belongs to, and whether the invitation was accepted.
/// </summary>
public partial class TenantsPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;

    public string Key => "tenants";

    public int Order => 50;

    public string Purpose => "Deciding which business's data you can see, and which you have been invited to.";

    public string Retention => "For as long as the membership exists. An account made by an invitation nobody answers is deleted, with the invitation, 30 days after it was created. Leaving a business clears the acceptance; deleting your account removes the membership row.";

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
                TenantTitle = tenantUser.Tenant!.Title ?? tenantUser.Tenant.Name,
                // Null while the invitation is still open, or after you left the business.
                tenantUser.AcceptedOn,
                tenantUser.InvitedAs,
                tenantUser.LastUsedOn,
                tenantUser.DisabledOn
            })
            .ToArrayAsync(cancellationToken);

        return JsonSerializer.SerializeToNode(memberships, IPersonalDataSource.SerializerOptions);
    }
}
