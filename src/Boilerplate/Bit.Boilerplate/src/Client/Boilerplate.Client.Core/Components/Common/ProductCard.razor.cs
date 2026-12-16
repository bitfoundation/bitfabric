using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// A product as a shopper sees it in a list: its picture, name, category and price, opening its page. Without a
/// <see cref="Product"/> it is the placeholder of one that is still loading.
/// </summary>
public partial class ProductCard
{
    [Parameter] public ProductDto? Product { get; set; }

    /// <summary>The heading level of the product's name, so it fits the outline of the page around it.</summary>
    [Parameter] public int HeadingLevel { get; set; } = 3;

    /// <summary>
    /// Fills the height its container gives it, the picture taking what the name and the price leave, as the one product
    /// a spotlight shows at a time; its picture loads right away rather than when it scrolls into view.
    /// </summary>
    [Parameter] public bool Featured { get; set; }

    [Parameter] public string? Class { get; set; }

    private string? CoverRatio => Featured ? null : "4 / 3";
}
