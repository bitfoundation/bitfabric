namespace Bit.Fabric.Server.Api.Features.Monitoring.Models;

public partial class ProjectMaintenanceWindow : IAuditable
{
    AuditItemType IAuditable.AuditItemType => AuditItemType.MaintenanceWindow;

    string? IAuditable.AuditTitle => Title;
}
