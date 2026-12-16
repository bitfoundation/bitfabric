//+:cnd:noEmit
using Microsoft.EntityFrameworkCore.ChangeTracking;
namespace Boilerplate.Server.Api.Features.Audit;

public partial class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        builder.Property(e => e.Action).HasConversion<string>().HasMaxLength(64);
        builder.Property(e => e.ItemType).HasConversion<string>().HasMaxLength(64);

        builder.Property(e => e.Changes).HasConversion(
            changes => JsonSerializer.Serialize(changes, AuditJsonContext.Default.ListAuditChangeDto),
            json => JsonSerializer.Deserialize(json, AuditJsonContext.Default.ListAuditChangeDto) ?? new(),
            new ValueComparer<List<AuditChangeDto>>(
                (a, b) => a!.Select(c => new { c.Field, c.Before, c.After }).SequenceEqual(b!.Select(c => new { c.Field, c.Before, c.After })),
                c => c.Aggregate(0, (hash, change) => HashCode.Combine(hash, change.Field, change.Before, change.After)),
                c => c.Select(change => new AuditChangeDto(change.Field, change.Before, change.After)).ToList()));

        //#if (multitenant == true)
        builder.HasIndex(e => new { e.TenantId, e.At });
        //#endif
        builder.HasIndex(e => new { e.ItemType, e.ItemId, e.At });
        builder.HasIndex(e => new { e.UserId, e.At });
        builder.HasIndex(e => new { e.AboutUserId, e.At });
        builder.HasIndex(e => e.At);
    }
}

[JsonSerializable(typeof(List<AuditChangeDto>))]
public partial class AuditJsonContext : JsonSerializerContext;
