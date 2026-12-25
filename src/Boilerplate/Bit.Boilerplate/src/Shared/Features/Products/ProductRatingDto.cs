namespace Boilerplate.Shared.Features.Products;

/// <summary>The stars somebody gives a product, signed in or not.</summary>
[DtoResourceType(typeof(AppStrings))]
public partial class ProductRatingDto
{
    [Range(1, 5, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductYourRating))]
    public int Stars { get; set; }

    /// <summary>The random id their app keeps on the device, which stands for a shopper who isn't signed in.</summary>
    public Guid VisitorId { get; set; }
}
