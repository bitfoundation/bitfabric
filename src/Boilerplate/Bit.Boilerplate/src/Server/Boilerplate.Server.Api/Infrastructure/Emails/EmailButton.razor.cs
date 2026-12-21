using Boilerplate.Server.Api.Resources;
using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Infrastructure.Emails;

public partial class EmailButton
{
    [Parameter, EditorRequired] public Uri Href { get; set; } = default!;

    [Parameter, EditorRequired] public string Text { get; set; } = default!;

    [Parameter] public bool WithFallback { get; set; } = true;

    [AutoInject] public IStringLocalizer<ApiStrings> EmailLocalizer { get; set; } = default!;
}
