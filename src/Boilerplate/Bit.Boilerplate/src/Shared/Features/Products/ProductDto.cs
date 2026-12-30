//+:cnd:noEmit
namespace Boilerplate.Shared.Features.Products;

[DtoResourceType(typeof(AppStrings))]
public partial class ProductDto
{
    /// <summary>What the cached pages and api answers about one product are tagged by, so one purge clears them all.</summary>
    public const string CacheTagTemplate = "Product-{id}";

    /// <summary>The tag of what shows other products beside one: every product's page, and the api answers behind those rows.</summary>
    public const string OtherProductsCacheTag = "other-products";

    public Guid Id { get; set; }

    /// <summary>
    /// The product's ShortId is used to create a more human-friendly URL.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int ShortId { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [MaxLength(64, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Name))]
    public string? Name { get; set; }

    /// <summary>Only for the server's <c>$filter</c>, as <see cref="CategorySearchText"/> is: the column of the same name, or the same text where no database fills it.</summary>
    [JsonIgnore]
    public string? SearchText { get => field ?? Name?.ToSearchText(); set; }

    [JsonIgnore]
    public string? CategorySearchText { get => field ?? CategoryName?.ToSearchText(); set; }

    /// <summary>The product in a sentence, which the store shows under its name.</summary>
    [MaxLength(160, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductSummary))]
    public string? Summary { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Range(0, double.MaxValue, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Price))]
    public decimal Price { get; set; }

    /// <summary>What it cost before, which the store shows struck through beside a lower <see cref="Price"/>.</summary>
    [Range(0, double.MaxValue, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductPreviousPrice))]
    public decimal? PreviousPrice { get; set; }

    /// <summary>
    /// The ISO 4217 code of the currency <see cref="Price"/> is an amount of. Null falls back to USD.
    /// </summary>
    [MaxLength(3, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? CurrencyIso { get; set; }

    /// <summary>
    /// The symbol <see cref="FormattedPrice"/> renders <see cref="Price"/> with - stored alongside
    /// <see cref="CurrencyIso"/> so no currency-to-symbol table has to live in code. Null falls back to
    /// <see cref="CurrencyIso"/>, then to $.
    /// </summary>
    [MaxLength(8, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? CurrencySymbol { get; set; }

    [MaxLength(4096, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Description))]
    public string? DescriptionHTML { get; set; }

    [MaxLength(4096, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? DescriptionText { get; set; }

    /// <summary>What makes it worth buying, in a few words each.</summary>
    public List<string> Highlights { get; set; } = [];

    public List<ProductSpecificationDto> Specifications { get; set; } = [];

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Category))]
    public Guid? CategoryId { get; set; }

    [Display(Name = nameof(AppStrings.Category))]
    public string? CategoryName { get; set; }

    [Range(0, int.MaxValue, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductStockQuantity))]
    public int StockQuantity { get; set; }

    /// <summary>How many days delivery takes; null leaves it out of the product's page, as the two under it do.</summary>
    [Range(0, 365, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductDeliveryDays))]
    public int? DeliveryDays { get; set; }

    [Range(0, 365, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductReturnDays))]
    public int? ReturnDays { get; set; }

    [Range(0, 1200, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductWarranty))]
    public int? WarrantyMonths { get; set; }

    /// <summary>A product that isn't published is only in the admin panel.</summary>
    public bool IsPublished { get; set; } = true;

    /// <summary>One of the few the store's home page opens with.</summary>
    public bool IsFeatured { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    /// <summary>Null until somebody rates it.</summary>
    public double? AverageRating { get; set; }

    public int RatingsCount { get; set; }

    /// <summary>How many shoppers gave it 1, 2, 3, 4 and 5 stars, in this order. Only a product read on its own has them.</summary>
    public List<int> RatingCounts { get; set; } = [];

    /// <summary>The approved ones.</summary>
    public int ReviewsCount { get; set; }

    /// <summary>The reviews waiting for an admin, which only the admin panel gets, for a product read on its own.</summary>
    public int PendingReviewsCount { get; set; }

    /// <summary>In the order the store shows them; the first one is the main picture.</summary>
    public List<ProductImageDto> Images { get; set; } = [];

    public long Version { get; set; }

    /// <summary>The main picture, or null when the product has none.</summary>
    public string? GetPrimaryMediumImageUrl(Uri absoluteServerAddress) => Images is [var mainImage, ..] ? mainImage.GetMediumUrl(absoluteServerAddress) : null;

    [JsonIgnore]
    public string FormattedPrice => FormatPrice(Price);

    /// <summary><see cref="PreviousPrice"/> while it's higher than the price, or else null.</summary>
    [JsonIgnore]
    public string? FormattedPreviousPrice => PreviousPrice > Price ? FormatPrice(PreviousPrice.Value) : null;

    /// <summary>How many percent less than <see cref="PreviousPrice"/> it costs now, or null when it doesn't.</summary>
    [JsonIgnore]
    public int? DiscountPercent => PreviousPrice > Price && (int)Math.Round((1 - (Price / PreviousPrice.Value)) * 100) is > 0 and var percent ? percent : null;

    /// <summary>
    /// The viewer's culture decides digits, separators and symbol placement - never the currency itself: formatting
    /// with the culture's own currency symbol would re-denominate the price, not translate it.
    /// </summary>
    private string FormatPrice(decimal price)
    {
        var currencySymbol = CurrencySymbol ?? CurrencyIso ?? "$";

        if (CultureInfoManager.InvariantGlobalization)
            return $"{currencySymbol}{price:N2}";

        var numberFormat = (NumberFormatInfo)CultureInfo.CurrentCulture.NumberFormat.Clone();
        numberFormat.CurrencySymbol = currencySymbol;
        if (decimal.Round(price, numberFormat.CurrencyDecimalDigits) != price) numberFormat.CurrencyDecimalDigits = 2; // Persian and Japanese write their own currency without decimals.

        return CultureInfo.CurrentCulture.TextInfo.IsRightToLeft
                ? $"{price.ToString($"N{numberFormat.CurrencyDecimalDigits}")} {currencySymbol}"
                : price.ToString("C", numberFormat);
    }

    //#if (module == "Sales")
    public string PageUrl => $"{PageUrls.Product}/{ShortId}";
    //#endif
}
