using System.Text.Json;
using System.Text.Json.Nodes;
using Bit.Fabric.Server.Api.Features.PersonalData;

namespace Bit.Fabric.Server.Api.Features.Licensing;

/// <summary>The number of projects bit Fabric gave this account a free license for, when it isn't the one every account gets.</summary>
public partial class FreeLicensesPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;

    public string Key => "free-licenses";

    /// <summary>After the licenses it is about.</summary>
    public int Order => 110;

    public string Purpose => "How many of your projects get a free license, when bit Fabric gave your account a number other than the one every account gets.";

    public string Retention => "Until bit Fabric changes it back, or your account is deleted.";

    public PersonalDataErasure Erasure => PersonalDataErasure.CascadeFromUser;

    public async Task<JsonNode?> Export(Guid userId, CancellationToken cancellationToken)
    {
        var grant = await dbContext.FreeLicenseGrants.AsNoTracking()
            .Where(grant => grant.UserId == userId)
            .Select(grant => new { grant.Licenses, grant.GrantedOn })
            .FirstOrDefaultAsync(cancellationToken);

        return grant is null ? null : JsonSerializer.SerializeToNode(grant, IPersonalDataSource.SerializerOptions);
    }
}
