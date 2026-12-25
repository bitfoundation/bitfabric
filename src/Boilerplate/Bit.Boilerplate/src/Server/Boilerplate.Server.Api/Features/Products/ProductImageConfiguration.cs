namespace Boilerplate.Server.Api.Features.Products;

public partial class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
{
    public void Configure(EntityTypeBuilder<ProductImage> builder)
    {
        // The id of the uploaded file, never one the database makes.
        builder.Property(image => image.Id).ValueGeneratedNever();

        builder.HasOne(image => image.Product)
               .WithMany(product => product.Images)
               .HasForeignKey(image => image.ProductId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}
