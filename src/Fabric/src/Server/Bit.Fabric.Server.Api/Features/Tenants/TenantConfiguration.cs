namespace Bit.Fabric.Server.Api.Features.Tenants;

public partial class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    /// <summary>
    /// The Store team that gets created by this entity type configuration: the test accounts' team, which every data seed uses.
    /// </summary>
    public static readonly Guid SeededTenantId = Guid.Parse("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1");

    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.HasIndex(tenant => tenant.Name).IsUnique();

        builder.HasData(new Tenant
        {
            Id = SeededTenantId,
            Name = "store",
            Title = "Store",
            IsActive = true,
            Version = 1
        });
    }
}
