//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Products;

namespace Boilerplate.Server.Api.Features.Categories;

public partial class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        //#if (multitenant == true)
        // The category name must be unique within the tenant, not globally.
        builder.HasIndex(p => new { p.TenantId, p.Name }).IsUnique();
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        builder.HasIndex(p => p.Name).IsUnique();
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif

        builder.HasData(SampleCatalog.Categories);
    }
}
