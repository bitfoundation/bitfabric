using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Infrastructure.Emails;

/// <summary>A paragraph of an email's card, in its color for light and dark mode.</summary>
public partial class EmailParagraph
{
    [Parameter] public RenderFragment? ChildContent { get; set; }
}
