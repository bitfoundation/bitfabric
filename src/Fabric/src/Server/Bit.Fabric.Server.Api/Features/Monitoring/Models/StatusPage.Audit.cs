using Bit.Fabric.Server.Api.Features.Monitoring.Services;

namespace Bit.Fabric.Server.Api.Features.Monitoring.Models;

/// <summary>Known by its address, <c>/status/{slug}</c>.</summary>
public partial class StatusPage : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.StatusPage;

    string? IAuditable.AuditTitle => Slug;
}

public partial class StatusComponent : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.StatusComponent;

    string? IAuditable.AuditTitle => ProjectTexts.In(Name, CultureInfo.CurrentUICulture.Name);
}
