namespace Boilerplate.Server.Api.Features.Products;

public partial class ProductRatingConfiguration : IEntityTypeConfiguration<ProductRating>
{
    public void Configure(EntityTypeBuilder<ProductRating> builder)
    {
        builder.HasIndex(rating => new { rating.ProductId, rating.RaterId }).IsUnique();

        builder.HasOne(rating => rating.Product)
               .WithMany(product => product.Ratings)
               .HasForeignKey(rating => rating.ProductId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(rating => rating.User)
               .WithMany()
               .HasForeignKey(rating => rating.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasData(SampleCatalog.Ratings);
    }
}
