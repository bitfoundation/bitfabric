namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>
/// The ID token a device's own sign-in hands the app: Google's button in the browser and Android's sheet, or Apple's sheet
/// on an iPhone or iPad.
/// </summary>
[DtoResourceType(typeof(AppStrings))]
public partial class IdTokenSignInRequestDto
{
    /// <summary>Google or Apple.</summary>
    /// <example>"Google"</example>
    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [MaxLength(16, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? Provider { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [MaxLength(8192, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? IdToken { get; set; }

    /// <summary>The name Apple's sheet gives on the first sign-in only, which its token leaves out.</summary>
    /// <example>null</example>
    [MaxLength(256, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? FullName { get; set; }

    /// <example>"/"</example>
    [MaxLength(2048, ErrorMessage = nameof(AppStrings.MaxLengthAttribute_ValidationError))]
    public string? ReturnUrl { get; set; }
}
