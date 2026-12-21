using Boilerplate.Server.Api.Resources;
using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Infrastructure.Emails;

public partial class EmailCode
{
    [Parameter, EditorRequired] public string Code { get; set; } = default!;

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
