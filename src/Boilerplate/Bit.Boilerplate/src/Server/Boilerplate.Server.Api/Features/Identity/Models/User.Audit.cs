namespace Boilerplate.Server.Api.Features.Identity.Models;

/// <summary>Only the profile is recorded: the rest of a user's columns are stamps and counters the app keeps.</summary>
public partial class User : IAuditable
{
    private static readonly HashSet<string> auditedProperties = [nameof(FullName), nameof(Email), nameof(PhoneNumber), nameof(UserName), nameof(BirthDate), nameof(Gender)];

    IReadOnlySet<string>? IAuditable.AuditedProperties => auditedProperties;

    AuditItemType IAuditable.AuditItemType => AuditItemType.User;

    string? IAuditable.AuditTitle => DisplayName;

    Guid? IAuditable.AuditAboutUserId => Id;
}
