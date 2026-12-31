namespace Boilerplate.Shared.Features.Categories;

[DtoResourceType(typeof(AppStrings))]
public partial class CategoryDto
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Name))]
    [MaxLength(64, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Name { get; set; }

    /// <summary>Only for the server's <c>$filter</c>: the column of the same name, or the same text where no database fills it.</summary>
    [JsonIgnore]
    public string? SearchText { get => field ?? Name?.ToSearchText(); set; }

    [Display(Name = nameof(AppStrings.Color))]
    [MaxLength(16, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Color { get; set; } = "#FFCD56"; // The first of the form's preset colors.

    public int ProductsCount { get; set; }

    /// <summary>The main picture of one of its products, which stands for the category in the store.</summary>
    public Guid? CoverImageId { get; set; }

    public long Version { get; set; }
}
