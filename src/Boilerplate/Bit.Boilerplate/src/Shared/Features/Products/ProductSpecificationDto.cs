namespace Boilerplate.Shared.Features.Products;

/// <summary>A row of a product's specifications, such as Material: Stoneware, in the store's own words.</summary>
[DtoResourceType(typeof(AppStrings))]
public partial class ProductSpecificationDto
{
    [MaxLength(64, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Name { get; set; }

    [MaxLength(256, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Value { get; set; }

    public override string ToString() => $"{Name}: {Value}";
}
