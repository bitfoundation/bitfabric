using Bit.Fabric.Server.Api.Resources;
using Microsoft.AspNetCore.Components;

namespace Bit.Fabric.Server.Api.Infrastructure.Emails;

public partial class EmailCode
{
    [Parameter, EditorRequired] public string Code { get; set; } = default!;

    /// <summary>How long the code works, from the identity settings' lifetime of its kind.</summary>
    [Parameter] public TimeSpan? ValidFor { get; set; }

    [AutoInject] public IStringLocalizer<ApiStrings> EmailLocalizer { get; set; } = default!;

    private string ValidForText(TimeSpan validFor)
    {
        var minutes = (int)Math.Round(validFor.TotalMinutes);

        if (minutes <= 1)
            return EmailLocalizer[nameof(ApiStrings.EmailCodeValidOneMinute)];

        if (minutes < 120)
            return EmailLocalizer[nameof(ApiStrings.EmailCodeValidMinutes), minutes];

        return EmailLocalizer[nameof(ApiStrings.EmailCodeValidHours), (int)Math.Round(validFor.TotalHours)];
    }
}
