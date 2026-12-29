using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Features.Identity.Components;

public partial class SupportRequestAnsweredTemplate
{
    [Parameter] public SupportRequestAnsweredTemplateModel Model { get; set; } = default!;
    [AutoInject] public IStringLocalizer<ApiStrings> EmailLocalizer { get; set; } = default!;
}

public partial class SupportRequestAnsweredTemplateModel
{
    public string? DisplayName { get; set; }
    public required string Code { get; set; }
    public required Uri WebAppUrl { get; set; }
}
