namespace Bit.Fabric.Server.Api.Features.Monitoring.Models;

/// <summary>Known by the environment it is for.</summary>
public partial class ProjectSlaSettings : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.SlaSettings;

    string? IAuditable.AuditTitle => Monitoring?.Name;
}

/// <summary>Known by the environment it is for.</summary>
public partial class ProjectScanSettings : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.ScanSettings;

    string? IAuditable.AuditTitle => Monitoring?.Name;
}
