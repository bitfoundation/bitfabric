using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Infrastructure.Emails;

public partial class EmailParagraph
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
