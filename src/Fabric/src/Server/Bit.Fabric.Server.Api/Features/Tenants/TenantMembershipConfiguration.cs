namespace Bit.Fabric.Server.Api.Features.Tenants;

public partial class TenantMembershipConfiguration : IEntityTypeConfiguration<TenantMembership>
{
    public void Configure(EntityTypeBuilder<TenantMembership> builder)
    {
        builder.HasIndex(tm => new { tm.TenantId, tm.UserId }).IsUnique();

        builder.HasIndex(tm => new { tm.TenantId, tm.UserId }, "IX_TenantMemberships_TenantId_UserId_Accepted")
            .HasFilter($"\"{nameof(TenantMembership.AcceptedOn)}\" IS NOT NULL")
            ;
    }
}
