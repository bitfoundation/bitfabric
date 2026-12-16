namespace Bit.Fabric.Server.Api.Features.Monitoring.Models;

/// <summary>Known by the environment whose alerts it sends.</summary>
public partial class ProjectAlertRoute : IAuditable
{
    private static readonly HashSet<string> auditedProperties = [nameof(Step), nameof(DelayMinutes), nameof(Channel), nameof(UserId), nameof(Address), nameof(WebhookFormat)];

    IReadOnlySet<string>? IAuditable.AuditedProperties => auditedProperties;

    AuditItemType IAuditable.AuditItemType => AuditItemType.AlertRoute;

    string? IAuditable.AuditTitle => Monitoring?.Name;
}
