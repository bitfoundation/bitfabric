using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// A product as a shopper sees it in a list: its picture, name, category, price and rating, opening its page. Without a
/// <see cref="Product"/> it is the placeholder of one that is still loading.
/// </summary>
public partial class ProductCard
{
    [Parameter] public ProductDto? Product { get; set; }

    /// <summary>The heading level of the product's name, so it fits the outline of the page around it.</summary>
    [Parameter] public int HeadingLevel { get; set; } = 3;

    [Parameter] public string? Class { get; set; }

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
