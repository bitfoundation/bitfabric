namespace Bit.Fabric.Server.Api.Features.Projects.Models;

/// <summary>Only its name is the team's to change; the rest comes from its license or its app.</summary>
public partial class Project : IAuditable
{
    private static readonly HashSet<string> auditedProperties = [nameof(Name)];

    IReadOnlySet<string>? IAuditable.AuditedProperties => auditedProperties;

    AuditItemType IAuditable.AuditItemType => AuditItemType.Project;

    string? IAuditable.AuditTitle => Name;
}
