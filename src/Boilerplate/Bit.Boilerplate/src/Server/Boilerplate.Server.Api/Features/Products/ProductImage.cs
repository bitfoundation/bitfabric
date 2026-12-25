//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>One of a product's pictures. Its file is the attachment stored under the same id.</summary>
public partial class ProductImage
//#if (multitenant == true)
    : ITenantAware
//#endif
{
    public Guid Id { get; set; }

    [ForeignKey(nameof(ProductId))]
    public Product? Product { get; set; }

    public Guid ProductId { get; set; }

    /// <summary>Its place among the product's pictures; the first one is the main picture.</summary>
    public int Order { get; set; }

    [MaxLength(256)]
    public string? AltText { get; set; }

    //#if (multitenant == true)
    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }

    public Guid TenantId { get; set; }
    //#endif
}
