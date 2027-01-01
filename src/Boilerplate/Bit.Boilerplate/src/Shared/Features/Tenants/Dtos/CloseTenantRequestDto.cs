namespace Boilerplate.Shared.Features.Tenants.Dtos;

[DtoResourceType(typeof(AppStrings))]
public partial class CloseTenantRequestDto
{
    public Guid Id { get; set; }

    /// <summary>The tenant's <see cref="TenantDto.DisplayName"/>, typed by whoever closes it.</summary>
    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Name))]
    public string? Name { get; set; }
}
