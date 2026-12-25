namespace Boilerplate.Server.Api.Features.Products;

public partial class ProductReviewConfiguration : IEntityTypeConfiguration<ProductReview>
{
    public void Configure(EntityTypeBuilder<ProductReview> builder)
    {
        builder.HasUniqueIndexOnNullable(review => new { review.ProductId, review.UserId }, review => review.UserId);
        builder.HasIndex(review => new { review.ProductId, review.Status });

        builder.HasOne(review => review.Product)
               .WithMany(product => product.Reviews)
               .HasForeignKey(review => review.ProductId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(review => review.User)
               .WithMany()
               .HasForeignKey(review => review.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasData(SampleCatalog.Reviews);
    }
}
