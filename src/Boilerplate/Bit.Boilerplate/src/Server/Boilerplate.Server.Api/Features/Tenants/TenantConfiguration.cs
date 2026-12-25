//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.Tenants;

public partial class TenantConfiguration : IEntityTypeConfiguration<Tenant>
{
    /// <summary>
    /// The first of the two tenants a new database starts with, each with an admin and a member of its own. TenantProvider
    /// falls back to it, so it answers on every host that is no other tenant's.
    /// </summary>
    public static readonly Guid FallbackTenantId = Guid.Parse("b1f71671-a1d6-4f97-abb9-d87d7b47d6e1");

    /// <summary>The second one, which shows what a tenant keeps to itself.</summary>
    public static readonly Guid SummitTenantId = Guid.Parse("b1f71671-a1d6-4f97-abb9-d87d7b47d6e2");

    public void Configure(EntityTypeBuilder<Tenant> builder)
    {
        builder.HasIndex(tenant => tenant.Name).IsUnique();

        builder.HasData(new Tenant
        {
            Id = FallbackTenantId,
            Name = "willow",
            Title = "Willow Home",
            IsActive = true,
            Version = 1
        });

        builder.HasData(new Tenant
        {
            Id = SummitTenantId,
            Name = "summit",
            Title = "Summit Outdoor",
            AccentColor = "#c2541d",
            IsActive = true,
            Version = 1
        });

        // Unique among the verified only: an unverified claim can't keep the domain's real owner from verifying it.
        builder.HasUniqueIndexOnNullable(tenant => tenant.Domain, filterColumn: tenant => tenant.DomainVerifiedOn);
    }
}
