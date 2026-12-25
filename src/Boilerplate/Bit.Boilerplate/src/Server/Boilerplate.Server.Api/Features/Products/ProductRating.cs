//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>How many stars somebody gave a product. Anyone can, signed in or not, once for each product.</summary>
public partial class ProductRating
//#if (multitenant == true)
    : ITenantAware
//#endif
{
    public Guid Id { get; set; }

    [ForeignKey(nameof(ProductId))]
    public Product? Product { get; set; }

    public Guid ProductId { get; set; }

    /// <summary>The user's id, or for somebody who isn't signed in, the random one their app keeps on the device.</summary>
    public Guid RaterId { get; set; }

    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }

    /// <summary>Null when they weren't signed in.</summary>
    public Guid? UserId { get; set; }

    [Range(1, 5)]
    public int Stars { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    //#if (multitenant == true)
    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }

    public Guid TenantId { get; set; }
    //#endif
}
