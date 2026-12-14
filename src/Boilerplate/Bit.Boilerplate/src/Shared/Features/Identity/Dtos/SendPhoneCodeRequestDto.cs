namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>Sends the code a step just texted over another channel too: the same code, once per channel.</summary>
[DtoResourceType(typeof(AppStrings))]
public partial class SendPhoneCodeRequestDto
{
    public PhoneCodeChannel Channel { get; set; }

    public PhoneCodePurpose Purpose { get; set; }

    /// <summary>The number the code was texted to. A signed-in user leaves it out for their own number.</summary>
    /// <example>"+31684207362"</example>
    [Phone(ErrorMessage = nameof(AppStrings.PhoneAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.PhoneNumber))]
    public string? PhoneNumber { get; set; }
}
