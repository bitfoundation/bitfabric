namespace Boilerplate.Server.Api.Features.Products;

public class PendingCachePurgeConfiguration : IEntityTypeConfiguration<PendingCachePurge>
{
    public void Configure(EntityTypeBuilder<PendingCachePurge> builder)
    {
        builder.HasIndex(purge => purge.Tag);
    }
}
