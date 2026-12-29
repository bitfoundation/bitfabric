namespace Boilerplate.Server.Api.Features.Caching;

public class PendingCachePurgeConfiguration : IEntityTypeConfiguration<PendingCachePurge>
{
    public void Configure(EntityTypeBuilder<PendingCachePurge> builder)
    {
        builder.HasIndex(purge => purge.Tag);
    }
}
