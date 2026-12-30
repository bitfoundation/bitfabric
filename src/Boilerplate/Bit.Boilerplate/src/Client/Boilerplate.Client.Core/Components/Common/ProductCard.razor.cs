using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// A product as a shopper sees it in a list: its picture, name, category, price and rating, opening its page. Without a
/// <see cref="Product"/> it is the placeholder of one that is still loading.
/// </summary>
public partial class ProductCard
{
    /// <summary>What a list of products asks for: all a card shows, without the descriptions, which would be most of the answer. The pictures are asked for with Expand.</summary>
    public const string Select = $"{nameof(ProductDto.Id)},{nameof(ProductDto.ShortId)},{nameof(ProductDto.Name)},{nameof(ProductDto.CategoryName)},{nameof(ProductDto.Price)},{nameof(ProductDto.PreviousPrice)},{nameof(ProductDto.CurrencyIso)},{nameof(ProductDto.CurrencySymbol)},{nameof(ProductDto.StockQuantity)},{nameof(ProductDto.CreatedOn)},{nameof(ProductDto.AverageRating)},{nameof(ProductDto.RatingsCount)}";

    [Parameter] public ProductDto? Product { get; set; }

    /// <summary>The heading level of the product's name, so it fits the outline of the page around it.</summary>
    [Parameter] public int HeadingLevel { get; set; } = 3;

    [Parameter] public string? Class { get; set; }

    /// <summary>A product is a class instance, which would re-render the card on each render of the list around it.</summary>
    protected override object? GetParametersRenderKey() => (Product, HeadingLevel, Class);

    private bool IsSoldOut => Product is { StockQuantity: <= 0 };

    /// <summary>The one thing about it that matters most, on its picture.</summary>
    private string? Mark => Product switch
    {
        null => null,
        { StockQuantity: <= 0 } => Localizer[nameof(AppStrings.ProductOutOfStock)],
        { DiscountPercent: { } percent } => $"−{percent}%",
        _ when Product.CreatedOn > DateTimeOffset.UtcNow.AddDays(-30) => Localizer[nameof(AppStrings.ProductNew)],
        _ => null
    };
}
