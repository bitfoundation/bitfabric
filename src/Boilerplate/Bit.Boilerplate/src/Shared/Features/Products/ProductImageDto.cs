using Boilerplate.Shared.Features.Attachments;

namespace Boilerplate.Shared.Features.Products;

/// <summary>One of a product's pictures. Another picture is another id, so its address never shows an older one from a cache.</summary>
[DtoResourceType(typeof(AppStrings))]
public partial class ProductImageDto
{
    public Guid Id { get; set; }

    [MaxLength(256, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.AltText))]
    public string? AltText { get; set; }

    /// <summary>For the lists and the thumbnails.</summary>
    public string GetMediumUrl(Uri absoluteServerAddress) => GetUrl(absoluteServerAddress, AttachmentKind.ProductPrimaryImageMedium);

    /// <summary>For the product's own page, where a shopper looks at it closely.</summary>
    public string GetOriginalUrl(Uri absoluteServerAddress) => GetUrl(absoluteServerAddress, AttachmentKind.ProductPrimaryImageOriginal);

    private string GetUrl(Uri absoluteServerAddress, AttachmentKind kind) => new Uri(absoluteServerAddress, $"/api/v1/Attachment/GetAttachment/{Id}/{kind}").ToString();
}
