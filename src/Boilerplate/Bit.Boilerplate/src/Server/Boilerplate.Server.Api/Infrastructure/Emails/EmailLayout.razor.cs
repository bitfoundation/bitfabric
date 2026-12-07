using Boilerplate.Server.Api.Features.Identity.Resources;
using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Infrastructure.Emails;

public partial class EmailLayout
{
    // Keeps the inbox's preview to the preheader.
    private static readonly string PreheaderFiller = string.Concat(Enumerable.Repeat("&#847;&zwnj;&nbsp;", 60));

    [Parameter, EditorRequired] public string Title { get; set; } = default!;

    /// <summary>The line an inbox shows after the subject.</summary>
    [Parameter, EditorRequired] public string Preheader { get; set; } = default!;

    [Parameter, EditorRequired] public string Heading { get; set; } = default!;

    [Parameter, EditorRequired] public Uri WebAppUrl { get; set; } = default!;

    [Parameter] public string? Why { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    [AutoInject] public IStringLocalizer<EmailStrings> EmailLocalizer { get; set; } = default!;

    private string LogoUrl => $"{WebAppUrl.AbsoluteUri.TrimEnd('/')}/images/icons/bit-logo.png";
}
