using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>A product's pictures on its page, one at a time, each opening over the whole screen to look at it closely.</summary>
public partial class ProductGallery
{
    [Parameter, EditorRequired] public List<ProductImageDto> Images { get; set; } = [];

    private bool isZoomed;
    private int selectedPage = 1;

    private ProductImageDto? Selected => Images.ElementAtOrDefault(selectedPage - 1) ?? Images.FirstOrDefault();

    private string NameOf(ProductImageDto image) => string.IsNullOrWhiteSpace(image.AltText) ? Localizer[nameof(AppStrings.ProductPictureNumber), Images.IndexOf(image) + 1] : image.AltText;
}
