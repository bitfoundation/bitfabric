namespace Boilerplate.Shared.Features.Categories;

[DtoResourceType(typeof(AppStrings))]
public partial class CategoryDto
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Name))]
    [MaxLength(64, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Name { get; set; }

    [Display(Name = nameof(AppStrings.Color))]
    [MaxLength(16, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Color { get; set; } = "#FFFFFF";

    public int ProductsCount { get; set; }

    /// <summary>The main picture of one of its products, which stands for the category in the store.</summary>
    public Guid? CoverImageId { get; set; }

    public long Version { get; set; }
}
