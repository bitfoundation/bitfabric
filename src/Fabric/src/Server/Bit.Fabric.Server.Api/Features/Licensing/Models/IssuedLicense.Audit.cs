namespace Bit.Fabric.Server.Api.Features.Licensing.Models;

/// <summary>What the license grants; the rest of its row is the signed document, its claim by bit CLI and what the link reported.</summary>
public partial class IssuedLicense : IAuditable
{
    private static readonly HashSet<string> auditedProperties = [nameof(ProjectId), nameof(Plan), nameof(FirstCommit), nameof(ExpiresOn)];

    IReadOnlySet<string>? IAuditable.AuditedProperties => auditedProperties;

    AuditItemType IAuditable.AuditItemType => AuditItemType.License;

    string? IAuditable.AuditTitle => Project?.Name;
}
