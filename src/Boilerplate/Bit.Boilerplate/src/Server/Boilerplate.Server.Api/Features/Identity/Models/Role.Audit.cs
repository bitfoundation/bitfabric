namespace Boilerplate.Server.Api.Features.Identity.Models;

public partial class Role : IAuditable
{
    private static readonly HashSet<string> auditedProperties = [nameof(Name)];

    IReadOnlySet<string>? IAuditable.AuditedProperties => auditedProperties;

    AuditItemType IAuditable.AuditItemType => AuditItemType.UserGroup;

    string? IAuditable.AuditTitle => Name;
}
