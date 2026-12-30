//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Categories;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Server.Api.Features.Products;

public partial class Product
//#if (multitenant == true)
    : ITenantAware
//#endif
{
    public Guid Id { get; set; }

    /// <summary>
    /// The product's ShortId is used to create a more human-friendly URL.
    /// </summary>
    [Range(0, int.MaxValue), NotAudited]
    public int ShortId { get; set; }

    [Required, MaxLength(64)]
    public string? Name { get; set; }

    /// <summary>What the lists of products are searched by (See <see cref="StringExtensions.ToSearchText"/>). EF Core saves it with the row.</summary>
    [NotAudited]
    public string SearchText { get => (Name ?? string.Empty).ToSearchText(); private set { } }

    /// <summary>The product in a sentence, which the store shows under its name.</summary>
    [MaxLength(160)]
    public string? Summary { get; set; }

    [Range(0, double.MaxValue)]
    public decimal Price { get; set; }

    /// <summary>What it cost before, which the store shows struck through beside a lower <see cref="Price"/>.</summary>
    [Range(0, double.MaxValue)]
    public decimal? PreviousPrice { get; set; }

    /// <summary>
    /// The ISO 4217 code of the currency <see cref="Price"/> is an amount of (See ProductDto.FormattedPrice).
    /// Null falls back to USD.
    /// </summary>
    [MaxLength(3)]
    public string? CurrencyIso { get; set; }

    /// <summary>
    /// The symbol <see cref="Price"/> renders with (See ProductDto.FormattedPrice) - stored alongside
    /// <see cref="CurrencyIso"/> so no currency-to-symbol table has to live in code. Null falls back to $.
    /// </summary>
    [MaxLength(8)]
    public string? CurrencySymbol { get; set; }

    /// <summary>
    /// The product page renders it as it is, so whatever saves it runs it through the HTML sanitizer first (See
    /// ProductController). The activity log records <see cref="DescriptionText"/> instead: a change of words reads there,
    /// one of markup doesn't.
    /// </summary>
    [MaxLength(4096), NotAudited]
    public string? DescriptionHTML { get; set; }

    [MaxLength(4096)]
    public string? DescriptionText { get; set; }

    /// <summary>What makes it worth buying, in a few words each. JSON in one column, as are <see cref="Specifications"/>: neither is read without the product.</summary>
    public List<string> Highlights { get; set; } = [];

    public List<ProductSpecificationDto> Specifications { get; set; } = [];

    [Range(0, int.MaxValue)]
    public int StockQuantity { get; set; }

    [Range(0, 365)]
    public int? DeliveryDays { get; set; }

    [Range(0, 365)]
    public int? ReturnDays { get; set; }

    [Range(0, 1200)]
    public int? WarrantyMonths { get; set; }

    /// <summary>A product that isn't published is only in the admin panel.</summary>
    public bool IsPublished { get; set; } = true;

    /// <summary>One of the few the store's home page opens with.</summary>
    public bool IsFeatured { get; set; }

    [NotAudited]
    public DateTimeOffset CreatedOn { get; set; }

    [ForeignKey(nameof(CategoryId))]
    public Category? Category { get; set; }

    public Guid CategoryId { get; set; }

    public long Version { get; set; }

    //#if (multitenant == true)
    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }

    public Guid TenantId { get; set; }
    //#endif

    public List<ProductImage> Images { get; set; } = [];

    public List<ProductRating> Ratings { get; set; } = [];

    public List<ProductReview> Reviews { get; set; } = [];

    //#if (database == "PostgreSQL")
    public Pgvector.Vector? Embedding { get; set; }
    //#elif (database == "SqlServer")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public Microsoft.Data.SqlTypes.SqlVector<float>? Embedding { get; set; }
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif
}
