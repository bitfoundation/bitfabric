using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Features.Identity.Components;

public partial class NewSignInTemplate
{
    [Parameter] public NewSignInTemplateModel Model { get; set; } = default!;
    [Parameter] public HttpContext HttpContext { get; set; } = default!;
    [AutoInject] public IStringLocalizer<EmailStrings> EmailLocalizer { get; set; } = default!;
}

public partial class NewSignInTemplateModel
{
    public string? DisplayName { get; set; }
    public required string Device { get; set; }
    public required string Ip { get; set; }
    public required string At { get; set; }
    public required Uri SessionsLink { get; set; }
}
