namespace Bit.Fabric.Server.Api.Features.Monitoring.Models;

/// <summary>What the team sets on an environment; the rest of its row is what every round of checks writes.</summary>
public partial class ProjectMonitoring : IAuditable
{
    private static readonly HashSet<string> auditedProperties = [nameof(ProjectId), nameof(Environment), nameof(Address), nameof(TimeZoneId), nameof(Locations)];

    IReadOnlySet<string>? IAuditable.AuditedProperties => auditedProperties;

    AuditItemType IAuditable.AuditItemType => AuditItemType.Monitoring;

    string? IAuditable.AuditTitle => Name;
}
