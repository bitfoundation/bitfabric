namespace Boilerplate.Shared.Features.Products;

/// <summary>What a signed-in shopper wrote about a product, which the store shows once an admin approves it.</summary>
[DtoResourceType(typeof(AppStrings))]
public partial class ProductReviewDto
{
    public Guid Id { get; set; }

    public string? AuthorName { get; set; }

    [Range(1, 5, ErrorMessage = nameof(AppStrings.RangeAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductYourRating))]
    public int Rating { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [MaxLength(1000, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.ProductReview))]
    public string? Text { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    public ProductReviewStatus Status { get; set; }
}

public enum ProductReviewStatus
{
    Pending = 0,
    Approved = 1,
    Rejected = 2
}
