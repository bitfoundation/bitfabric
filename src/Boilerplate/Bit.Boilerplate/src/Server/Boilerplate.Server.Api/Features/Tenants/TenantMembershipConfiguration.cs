//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Tenants;

public partial class TenantMembershipConfiguration : IEntityTypeConfiguration<TenantMembership>
{
    public void Configure(EntityTypeBuilder<TenantMembership> builder)
    {
        builder.HasIndex(tm => new { tm.TenantId, tm.UserId }).IsUnique();

        //#if (database != "MySql")
        builder.HasIndex(tm => new { tm.TenantId, tm.UserId }, "IX_TenantMemberships_TenantId_UserId_Accepted")
            //#if (database == "PostgreSQL")
            .HasFilter($"\"{nameof(TenantMembership.AcceptedOn)}\" IS NOT NULL")
            //#else
            .HasFilter($"[{nameof(TenantMembership.AcceptedOn)}] IS NOT NULL")
            //#endif
            ;
        //#endif

        var willowAdminUserId = Guid.Parse("6ff71671-a1d6-4f97-abb9-d87d7b47d6e5");
        var defaultTestUserId = Guid.Parse("8ff71671-a1d6-4f97-abb9-d87d7b47d6e7");
        var willowUserId = Guid.Parse("4ff71671-a1d6-4f97-abb9-d87d7b47d6e4");
        var summitAdminUserId = Guid.Parse("3ff71671-a1d6-4f97-abb9-d87d7b47d6e6");
        var summitUserId = Guid.Parse("2ff71671-a1d6-4f97-abb9-d87d7b47d6e8");

        // The value of AcceptedOn is set upfront for the users that have created the tenant (data seed in this case).
        builder.HasData(new TenantMembership
        {
            Id = Guid.Parse("5ff71671-a1d6-4f97-abb9-d87d7b47d6e2"),
            TenantId = TenantConfiguration.FallbackTenantId,
            UserId = willowAdminUserId,
            AcceptedOn = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default)
        });

        builder.HasData(new TenantMembership
        {
            Id = Guid.Parse("5ff71671-a1d6-4f97-abb9-d87d7b47d6e3"),
            TenantId = TenantConfiguration.FallbackTenantId,
            UserId = defaultTestUserId,
            AcceptedOn = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default)
        });

        // An accepted member, so a tenant gets selected for them at sign-in and the features of the tenant's members group
        // reach their token (See IdentityController.GetTenantId).
        builder.HasData(new TenantMembership
        {
            Id = Guid.Parse("5ff71671-a1d6-4f97-abb9-d87d7b47d6e1"),
            TenantId = TenantConfiguration.FallbackTenantId,
            UserId = willowUserId,
            AcceptedOn = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default)
        });

        builder.HasData(new TenantMembership
        {
            Id = Guid.Parse("5ff71671-a1d6-4f97-abb9-d87d7b47d6e4"),
            TenantId = TenantConfiguration.SummitTenantId,
            UserId = summitAdminUserId,
            AcceptedOn = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default)
        });

        builder.HasData(new TenantMembership
        {
            Id = Guid.Parse("5ff71671-a1d6-4f97-abb9-d87d7b47d6e5"),
            TenantId = TenantConfiguration.SummitTenantId,
            UserId = summitUserId,
            AcceptedOn = new DateTimeOffset(new DateOnly(2023, 1, 1), default, default)
        });
    }
}
