namespace Bit.Fabric.Shared.Features.Audit;

/// <summary>What kind of thing a row of the activity log is about. Stored by name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AuditItemType>))]
public enum AuditItemType
{
    /// <summary>Someone's sign-ins and security: the row's item is the user's own account.</summary>
    Account,
    User,
    UserGroup,
    Setting,
    /// <summary>A Hangfire job: the row's item id is the job's.</summary>
    BackgroundJob,
    /// <summary>A table of the app's database, which the row names in its title: it has no item id.</summary>
    Table,
    /// <summary>A team.</summary>
    Tenant,
    Project,
    /// <summary>One environment of a project that bit Fabric watches, and its settings.</summary>
    Monitoring,
    AlertRoute,
    MaintenanceWindow,
    /// <summary>An incident or an announcement, and the updates the team posts on it.</summary>
    Incident,
    StatusPage,
    StatusComponent,
    SlaSettings,
    ScanSettings,
    License
}
