//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Boilerplate.Server.Api.Features.Products;

public partial class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        //#if (multitenant == true)
        builder.HasIndex(p => new { p.TenantId, p.Name }).IsUnique();
        // The store's newest products, its featured ones and each category's picture.
        builder.HasIndex(p => new { p.TenantId, p.IsPublished, p.CreatedOn });
        builder.HasIndex(p => new { p.TenantId, p.IsPublished, p.IsFeatured, p.CreatedOn });
        builder.HasIndex(p => new { p.TenantId, p.CategoryId, p.IsPublished, p.IsFeatured, p.CreatedOn }).HasDatabaseName("IX_Products_CategoryPictures"); // Its default name is too long for PostgreSQL.
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        builder.HasIndex(p => p.Name).IsUnique();
        // The store's newest products, its featured ones and each category's picture.
        builder.HasIndex(p => new { p.IsPublished, p.CreatedOn });
        builder.HasIndex(p => new { p.IsPublished, p.IsFeatured, p.CreatedOn });
        builder.HasIndex(p => new { p.CategoryId, p.IsPublished, p.IsFeatured, p.CreatedOn });
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        builder.HasIndex(p => p.ShortId).IsUnique();

        builder.HasOne(p => p.Category)
               .WithMany(c => c.Products)
               .HasForeignKey(p => p.CategoryId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.Property(p => p.Highlights).HasConversion(
            highlights => JsonSerializer.Serialize(highlights, ProductJsonContext.Default.ListString),
            json => JsonSerializer.Deserialize(json, ProductJsonContext.Default.ListString) ?? new(),
            new ValueComparer<List<string>>(
                (a, b) => a!.SequenceEqual(b!),
                highlights => highlights.Aggregate(0, (hash, highlight) => HashCode.Combine(hash, highlight)),
                highlights => highlights.ToList()));

        builder.Property(p => p.Specifications).HasConversion(
            specifications => JsonSerializer.Serialize(specifications, ProductJsonContext.Default.ListProductSpecificationDto),
            json => JsonSerializer.Deserialize(json, ProductJsonContext.Default.ListProductSpecificationDto) ?? new(),
            new ValueComparer<List<ProductSpecificationDto>>(
                (a, b) => a!.Select(row => new { row.Name, row.Value }).SequenceEqual(b!.Select(row => new { row.Name, row.Value })),
                specifications => specifications.Aggregate(0, (hash, row) => HashCode.Combine(hash, row.Name, row.Value)),
                specifications => specifications.Select(row => new ProductSpecificationDto { Name = row.Name, Value = row.Value }).ToList()));

        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (database == "PostgreSQL" || database == "SqlServer")
        builder.Property(p => p.ShortId).UseSequence("ProductShortId");
        //#endif
        //#if (database == "PostgreSQL" || database == "SqlServer")
        if (AppDbContext.IsEmbeddingEnabled)
        {
            builder.Property(p => p.Embedding).HasColumnType("vector(768)"); // What gte-multilingual-base returns, and what Program.Services.cs asks a hosted model for.
        }
        else
        {
            builder.Ignore(p => p.Embedding);
        }
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif

        //#if (IsInsideProjectTemplate == true)
        builder.Ignore(p => p.Embedding);
        //#endif

        builder.HasData(SampleCatalog.Products);
    }
}

[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(List<ProductSpecificationDto>))]
public partial class ProductJsonContext : JsonSerializerContext;
