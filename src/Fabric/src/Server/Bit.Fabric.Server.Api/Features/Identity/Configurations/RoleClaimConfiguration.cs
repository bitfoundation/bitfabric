using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace Bit.Fabric.Server.Api.Features.Identity.Configurations;

public partial class RoleClaimConfiguration : IEntityTypeConfiguration<RoleClaim>
{
    public void Configure(EntityTypeBuilder<RoleClaim> builder)
    {
        builder.HasIndex(roleClaim => new { roleClaim.RoleId, roleClaim.ClaimType, roleClaim.ClaimValue }).IsUnique();

        // The members group gets every feature that is neither a System nor a Management one
        var membersRoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8");
        foreach (var feature in AppFeatures.GetMembersFeatures())
        {
            Seed(membersRoleId, AppClaimTypes.FEATURES, feature.Value);
        }

        void Seed(Guid roleId, string claimType, string claimValue) => builder.HasData(new RoleClaim
        {
            Id = GetSeedId(roleId, claimType, claimValue),
            ClaimType = claimType,
            ClaimValue = claimValue,
            RoleId = roleId
        });
    }

    /// <summary>
    /// Made from the group and what it gives, never from the row's place in the list: admins change and delete these rows, so a
    /// migration that adds one may only insert it. A quota keeps its id when its number changes, as a group has one row of it.
    /// Negative, which the ids the database gives the rows the app adds never are.
    /// </summary>
    public static int GetSeedId(Guid roleId, string claimType, string claimValue)
    {
        var seed = ClaimGrantRules.IsSingleValued(claimType) ? $"{roleId}/{claimType}" : $"{roleId}/{claimType}/{claimValue}";

        return BinaryPrimitives.ReadInt32LittleEndian(SHA256.HashData(Encoding.UTF8.GetBytes(seed))) | int.MinValue;
    }
}
