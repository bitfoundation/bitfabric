namespace Boilerplate.Server.Api.Features.AppSettings;

/// <summary>
/// A setting's row is known by its key, which outlives the row: a reset deletes it, and the next save adds another. Its title
/// is the AppStrings key of the name the App settings page shows, which the client, without the server's settings, translates.
/// </summary>
public partial class AppSetting : IAuditable
{
    private static readonly HashSet<string> auditedProperties = [nameof(Value)];

    IReadOnlySet<string>? IAuditable.AuditedProperties => auditedProperties;

    AuditItemType IAuditable.AuditItemType => AuditItemType.Setting;

    string? IAuditable.AuditTitle => Key is null ? null : AppSettingsCatalog.Find(typeof(ServerApiSettings), Key)?.Attribute.Name ?? Key;

    string? IAuditable.AuditItemId => Key;
}
