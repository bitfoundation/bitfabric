namespace Boilerplate.Server.Api.Features.Audit;

/// <summary>
/// An entity whose additions, changes and deletions <see cref="AppDbContext"/> records in the activity log, each field
/// with its value before and after. Leave a property out with <see cref="NotAuditedAttribute"/>, or keep only some with
/// <see cref="AuditedProperties"/>; Version, UpdatedAt and the keys are always left out.
/// </summary>
public interface IAuditable
{
    AuditItemType AuditItemType { get; }

    /// <summary>The item's name as the log shows it.</summary>
    string? AuditTitle { get; }

    /// <summary>The id the log keeps for the item, when its key isn't the one people know it by.</summary>
    string? AuditItemId => null;

    /// <summary>The user whose account the change touches.</summary>
    Guid? AuditAboutUserId => null;

    /// <summary>Only these properties are recorded, for an entity with many more nobody needs in the log, such as <see cref="User"/>.</summary>
    IReadOnlySet<string>? AuditedProperties => null;

    /// <summary>What else of the item the save changes, outside its own row, such as a product's pictures.</summary>
    IEnumerable<AuditChangeDto> AuditMoreChanges => [];
}

/// <summary>Leaves the property out of the activity log.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotAuditedAttribute : Attribute;

/// <summary>A key, a token or a password: the log records that it changed, never its value, and Dev MCP never reads it.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class AuditSecretAttribute : Attribute;
