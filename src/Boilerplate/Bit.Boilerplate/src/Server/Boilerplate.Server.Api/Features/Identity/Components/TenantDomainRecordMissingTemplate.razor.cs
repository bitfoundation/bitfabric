using Microsoft.AspNetCore.Components;

namespace Boilerplate.Server.Api.Features.Identity.Components;

public partial class TenantDomainRecordMissingTemplate
{
    [Parameter] public TenantDomainRecordMissingTemplateModel Model { get; set; } = default!;
    [AutoInject] public IStringLocalizer<ApiStrings> EmailLocalizer { get; set; } = default!;
}

public partial class TenantDomainRecordMissingTemplateModel
{
    public required string DisplayName { get; set; }

    public required string TenantTitle { get; set; }

    public required string Domain { get; set; }

    public required string ServesUntil { get; set; }

    /// <summary>A background job sends this email, so no request says where the web app is.</summary>
    public required Uri WebAppUrl { get; set; }

    public required Uri Link { get; set; }
}
