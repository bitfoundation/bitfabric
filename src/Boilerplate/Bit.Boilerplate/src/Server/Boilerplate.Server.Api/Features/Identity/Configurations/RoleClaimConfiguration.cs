//+:cnd:noEmit

namespace Boilerplate.Server.Api.Features.Identity.Configurations;

public partial class RoleClaimConfiguration : IEntityTypeConfiguration<RoleClaim>
{
    public void Configure(EntityTypeBuilder<RoleClaim> builder)
    {
        builder.HasIndex(roleClaim => new { roleClaim.RoleId, roleClaim.ClaimType, roleClaim.ClaimValue }).IsUnique();

        // Seeded ids run DOWNWARDS from -1, and that is load-bearing. RoleClaim.Id is an auto-increment int that
        // runtime inserts also draw from (TenantController.Create, RoleManagementController.AddClaims), so numbering the
        // seed 1..N would put the seeded rows inside the range the database hands out: adding one AppFeatures members
        // feature later grows the seeded set and emits an InsertData for an id production already used, and the
        // migration fails half-applied. The auto-increment counter never produces negatives, so this range is private
        // to the seed. (PostgreSQL is safe too - Npgsql's sequence bumping uses GREATEST(max + 1, nextval()).)
        var id = -1;

        // The members group gets every feature that is neither a System nor a Management one
        var membersRoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e8");
        foreach (var feature in AppFeatures.GetMembersFeatures())
        {
            builder.HasData(new
            {
                Id = id--,
                ClaimType = AppClaimTypes.FEATURES,
                ClaimValue = feature.Value,
                RoleId = membersRoleId
            });
        }

        var premiumRoleId = Guid.Parse("6ff71673-a1d5-4f97-abb7-d87d6b47d5e9");
        builder.HasData(new RoleClaim
        {
            Id = id--,
            ClaimType = AppClaimTypes.MAX_PRIVILEGED_SESSIONS,
            ClaimValue = "5",
            RoleId = premiumRoleId
        });
        //#if (signalR == true)
        builder.HasData(new RoleClaim
        {
            Id = id--,
            ClaimType = AppClaimTypes.MAX_VOICE_CALL_MINUTES,
            ClaimValue = "10",
            RoleId = premiumRoleId
        });
        //#endif
        //#if (multitenant == true)
        builder.HasData(new RoleClaim
        {
            Id = id--,
            ClaimType = AppClaimTypes.MAX_TENANTS,
            ClaimValue = AppQuotas.UNLIMITED.ToString(CultureInfo.InvariantCulture),
            RoleId = premiumRoleId
        });
        //#endif

        var earlyAdoptersRoleId = Guid.Parse("5ff71674-a1d5-4f97-abb7-d87d6b47d5ea");
        builder.HasData(new RoleClaim
        {
            Id = id--,
            ClaimType = AppClaimTypes.FEATURES,
            ClaimValue = AppFeatures.AdminPanel.Dashboard_Customize,
            RoleId = earlyAdoptersRoleId
        });

        //#if (multitenant == true)
        var summitMembersRoleId = Guid.Parse("9ff71672-a1d5-4f97-abb7-d87d6b47d5e9");
        foreach (var feature in AppFeatures.GetMembersFeatures())
        {
            builder.HasData(new
            {
                Id = id--,
                ClaimType = AppClaimTypes.FEATURES,
                ClaimValue = feature.Value,
                RoleId = summitMembersRoleId
            });
        }
        //#endif
    }
}
