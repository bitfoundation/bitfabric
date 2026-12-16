//+:cnd:noEmit
using Microsoft.Extensions.Options;

namespace Boilerplate.Shared;

public partial class SharedSettings : IValidatableObject
{
    //#if (signalR == true)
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

[OptionsValidator]
public partial class SharedSettingsValidator : IValidateOptions<SharedSettings>
{
}
