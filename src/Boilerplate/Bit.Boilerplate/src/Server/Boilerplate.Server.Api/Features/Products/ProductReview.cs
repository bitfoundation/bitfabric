//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>What a shopper wrote about a product. The store shows it once an admin approves it.</summary>
public partial class ProductReview
//#if (multitenant == true)
    : ITenantAware
//#endif
{
    public Guid Id { get; set; }

    [ForeignKey(nameof(ProductId))]
    public Product? Product { get; set; }

    public Guid ProductId { get; set; }

    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }

    /// <summary>Null for the sample reviews, which no account wrote.</summary>
    public Guid? UserId { get; set; }

    /// <summary>Their full name when they wrote it, or null for somebody who gave none.</summary>
    [MaxLength(256)]
    public string? AuthorName { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [Required, MaxLength(1000)]
    public string? Text { get; set; }

    public ProductReviewStatus Status { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    //#if (multitenant == true)
    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }

    public Guid TenantId { get; set; }
    //#endif
}
