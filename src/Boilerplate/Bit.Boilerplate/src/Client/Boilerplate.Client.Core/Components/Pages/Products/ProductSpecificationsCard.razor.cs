using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages.Products;

/// <summary>The rows of a product's specifications, in the order its page shows them.</summary>
public partial class ProductSpecificationsCard
{
    /// <summary>Changed in place, the empty ones too: the form leaves those out as it saves.</summary>
    [Parameter, EditorRequired] public List<ProductSpecificationDto> Specifications { get; set; } = default!;

    private ProductSpecificationDto? added;

    private void Add() => Specifications.Add(added = new());

    private void Remove(ProductSpecificationDto row) => Specifications.Remove(row);
}
