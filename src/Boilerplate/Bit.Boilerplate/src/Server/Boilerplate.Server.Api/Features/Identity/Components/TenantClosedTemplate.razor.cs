using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Features.Identity.Components;

public partial class TenantClosedTemplate
{
    [Parameter] public TenantClosedTemplateModel Model { get; set; } = default!;
    [AutoInject] public IStringLocalizer<ApiStrings> EmailLocalizer { get; set; } = default!;
}

public partial class TenantClosedTemplateModel
{
    public required string DisplayName { get; set; }

    public required string Subject { get; set; }

    public required string TenantTitle { get; set; }

    public required string DeletionOn { get; set; }

    /// <inheritdoc cref="TenantDomainRecordMissingTemplateModel.WebAppUrl"/>
    public required Uri WebAppUrl { get; set; }

    public required Uri Link { get; set; }
}
