//+:cnd:noEmit
using Boilerplate.Shared.Features.Attachments;

namespace Boilerplate.Shared.Features.Identity.Dtos;

[DtoResourceType(typeof(AppStrings))]
public partial class UserDto : IValidatableObject
{
    public Guid Id { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.UserName))]
    public string? UserName { get; set; }

    [EmailAddress(ErrorMessage = nameof(AppStrings.EmailAddressAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.Email))]
    public string? Email { get; set; }

    [Phone(ErrorMessage = nameof(AppStrings.PhoneAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.PhoneNumber))]
    public string? PhoneNumber { get; set; }

    [Required(ErrorMessage = nameof(AppStrings.RequiredAttribute_ValidationError))]
    [Display(Name = nameof(AppStrings.FullName))]
    public string? FullName { get; set; }

    /// <summary>Only for the server's <c>$filter</c>: the column of the same name, or the same text where no database fills it.</summary>
    [JsonIgnore]
    public string? SearchText { get => field ?? $"{FullName}\n{UserName}\n{Email}\n{PhoneNumber}".ToSearchText(); set; }

    [Display(Name = nameof(AppStrings.Gender))]
    public Gender? Gender { get; set; }

    [Display(Name = nameof(AppStrings.BirthDate))]
    public DateTimeOffset? BirthDate { get; set; }

    public bool HasProfileImage { get; set; }

    public string? Version { get; set; }

    /// <summary>The newest session's last renewal, in Unix seconds; only the lists of users set it.</summary>
    [NotMapped]
    public long? LastSeenOn { get; set; }

    /// <summary>When the account was disabled: it can't sign in until it is enabled again. Null while it is enabled.</summary>
    public DateTimeOffset? DisabledOn { get; set; }

    //#if (multitenant == true)
    /// <summary>When the tenant the reader is signed into disabled the user, which leaves their other tenants alone; only the Users page's list sets it.</summary>
    [NotMapped]
    public DateTimeOffset? DisabledInTenantOn { get; set; }
    //#endif

    [NotMapped]
    public string? DisplayName => FullName ?? DisplayUserName;
    [NotMapped]
    public string? DisplayUserName => Email ?? PhoneNumber ?? UserName;

    public string? GetProfileImageUrl(Uri absoluteServerAddress)
    {
        return HasProfileImage is false
            ? null
            : new Uri(absoluteServerAddress, $"/api/v1/Attachment/GetAttachment/{Id}/{AttachmentKind.UserProfileImageSmall}?v={Version}").ToString();
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Email) && string.IsNullOrWhiteSpace(PhoneNumber))
            yield return new ValidationResult(
                errorMessage: nameof(AppStrings.EitherProvideEmailOrPhoneNumber),
                memberNames: [nameof(Email), nameof(PhoneNumber)]
            );
    }
}
