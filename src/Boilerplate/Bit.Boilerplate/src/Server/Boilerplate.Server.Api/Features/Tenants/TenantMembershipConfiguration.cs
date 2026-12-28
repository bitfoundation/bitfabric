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
    }
}
