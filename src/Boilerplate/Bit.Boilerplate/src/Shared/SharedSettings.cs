//+:cnd:noEmit
using Microsoft.Extensions.Options;

namespace Boilerplate.Shared;

public partial class SharedSettings : IValidatableObject
{
    [ValidateObjectMembers]
    public FeatureSwitches FeatureSwitches { get; set; } = new();

    /// <summary>The company that runs the app, which the terms page names as responsible for its users' data.</summary>
    [Required, ValidateObjectMembers]
    public CompanyOptions Company { get; set; } = default!;

    //#if (signalR == true)
    /// <summary>What the AI chat is called, in the app's texts and by itself. One name in every language, as typed.</summary>
    [Required, StringLength(32)]
    [RegularExpression(@"^[^\r\n]*$")]
    [EditableSetting(nameof(AppStrings.AppSettingAssistantName), AppSettingGroup.Brand,
        //#if (multitenant == true)
        Scope = AppSettingScope.Tenant,
        //#endif
        Description = nameof(AppStrings.AppSettingAssistantNameDescription))]
    public string AssistantName { get; set; } = default!;

    /// <summary>
    /// The longest a voice call with the AI lasts, whatever quota a user or user group has (See <see cref="AppQuotas.MaxVoiceCallMinutes"/>).
    /// </summary>
    [Range(1, int.MaxValue)]
    [EditableSetting(nameof(AppStrings.AppSettingMaxVoiceCallMinutes), AppSettingGroup.AI, Description = nameof(AppStrings.AppSettingMaxVoiceCallMinutesDescription))]
    public int MaxVoiceCallMinutes { get; set; }
    //#endif

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var validationResults = new List<ValidationResult>();

        return validationResults;
    }
}

public partial class CompanyOptions
{
    [Required]
    public string LegalName { get; set; } = default!;

    [Required]
    public string Address { get; set; } = default!;

    [Required, EmailAddress]
    public string Email { get; set; } = default!;

    [Required]
    public string Phone { get; set; } = default!;
}

/// <summary>
/// Turns a feature on or off for the whole app, or for whom, from the App settings page. The server refuses what a switch
/// turns off, whatever a client still shows, and the clients hide it from the same values.
//#if (multitenant == true)
/// A tenant may narrow the ones whose scope is <see cref="AppSettingScope.Tenant"/> (See <see cref="AppSettingsCatalog.OpensMore"/>).
//#endif
/// </summary>
public partial class FeatureSwitches
{
    //#if (signalR == true)
    [EditableSetting(nameof(AppStrings.AppSettingAiChat), AppSettingGroup.Features,
        //#if (multitenant == true)
        Scope = AppSettingScope.Tenant,
        //#endif
        Description = nameof(AppStrings.AppSettingAiChatDescription))]
    public FeatureAccess AiChat { get; set; }

    [AllowedValues(FeatureAccess.Off, FeatureAccess.SignedIn)]
    [EditableSetting(nameof(AppStrings.AppSettingVoiceCalls), AppSettingGroup.Features,
        //#if (multitenant == true)
        Scope = AppSettingScope.Tenant,
        //#endif
        Description = nameof(AppStrings.AppSettingVoiceCallsDescription))]
    public FeatureAccess VoiceCalls { get; set; }

    //#endif
    /// <summary>Off, no sign-up, one-time code, magic link or external sign-in creates an account (See IdentityController.EnsureSignUpIsOpen).</summary>
    [EditableSetting(nameof(AppStrings.AppSettingSignUp), AppSettingGroup.Features, Description = nameof(AppStrings.AppSettingSignUpDescription))]
    public bool SignUp { get; set; }

    [EditableSetting(nameof(AppStrings.AppSettingBirthDateAndGender), AppSettingGroup.Features, Description = nameof(AppStrings.AppSettingBirthDateAndGenderDescription))]
    public bool BirthDateAndGender { get; set; }
}

/// <summary>Who may use a feature (See <see cref="FeatureSwitches"/>). A switch lists the ones it offers with <see cref="AllowedValuesAttribute"/>.</summary>
public enum FeatureAccess
{
    /// <summary>No one, admins included.</summary>
    [Display(Name = nameof(AppStrings.FeatureAccessOff))]
    Off,

    /// <summary>Signed-in users, within what their user groups and their own quotas give them.</summary>
    [Display(Name = nameof(AppStrings.FeatureAccessSignedIn))]
    SignedIn,

    /// <summary>Visitors who aren't signed in too.</summary>
    [Display(Name = nameof(AppStrings.FeatureAccessEveryone))]
    Everyone
}

public static class FeatureAccessExtensions
{
    public static bool Allows(this FeatureAccess access, ClaimsPrincipal user)
    {
        return access is FeatureAccess.Everyone || (access is FeatureAccess.SignedIn && user.IsAuthenticated());
    }
}

[OptionsValidator]
public partial class SharedSettingsValidator : IValidateOptions<SharedSettings>
{
}
