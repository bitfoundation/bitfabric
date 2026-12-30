using Microsoft.AspNetCore.Components.Web;
using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>A product's pictures on its page, one at a time, each opening over the whole screen to look at it closely.</summary>
public partial class ProductGallery
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    [Parameter, EditorRequired] public List<ProductImageDto> Images { get; set; } = [];

    private double zoom = 1;
    private bool isZoomed;
    private int selectedPage = 1;
    private readonly Dictionary<Guid, ElementReference> pictures = [];

    private ProductImageDto? Selected => Images.ElementAtOrDefault(selectedPage - 1) ?? Images.FirstOrDefault();

    /// <summary>A zoomed picture takes the drags and the arrow keys itself, to be moved around.</summary>
    private bool CanBrowse => Images.Count > 1 && zoom <= 1;

    /// <summary>Closing it leaves the shopper on the picture they saw last, which may be another one than they opened.</summary>
    private async Task ShowViewer(bool isOpen)
    {
        isZoomed = isOpen;

        if (isOpen is false && Selected is { } selected) await pictures[selected.Id].FocusAsync(preventScroll: true);
    }

    private void Browse(int step)
    {
        zoom = 1;
        selectedPage = ((selectedPage - 1 + step + Images.Count) % Images.Count) + 1;
    }

    private void HandleViewerKeyDown(KeyboardEventArgs e)
    {
        if (CanBrowse is false || e.Key is not ("ArrowLeft" or "ArrowRight")) return;

        Browse((e.Key is "ArrowRight") == (CurrentDir is not BitDir.Rtl) ? 1 : -1);
    }

    private void HandleViewerSwipe(BitSwipeTrapTriggerArgs e)
    {
        if (CanBrowse is false) return;

        // The picture is pushed away, so the next one comes from where the page reads on to.
        Browse((e.Direction is BitPlacement.Left) == (CurrentDir is not BitDir.Rtl) ? 1 : -1);
    }

    private string NameOf(ProductImageDto image) => string.IsNullOrWhiteSpace(image.AltText) ? Localizer[nameof(AppStrings.ProductPictureNumber), Images.IndexOf(image) + 1] : image.AltText;
}
