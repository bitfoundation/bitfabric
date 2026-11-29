namespace Boilerplate.Shared.Features.Diagnostic;

/// <summary>
/// The body of /bitfabric/v1/health (See MapBitFabricEndpoints). It keeps the HealthChecks UI format's names and adds what a
/// monitor needs on top: when the report was made, and each check's failure status and timeout. And which
/// build answered, on which instance, since when: a monitor that polls this marks a deployment where
/// <see cref="ApplicationVersion"/> changes, and a restart where it stays and <see cref="StartedAt"/> moves.
/// </summary>
public class HealthReportDto
{
    public HealthCheckStatus Status { get; set; }

    public TimeSpan TotalDuration { get; set; }

    public DateTimeOffset CheckedAt { get; set; }

    /// <summary>
    /// The entry assembly's informational version. A Release build carries its commit after a '+'
    /// (IncludeSourceRevisionInInformationalVersion, see Directory.Build.props).
    /// </summary>
    public string? ApplicationVersion { get; set; }

    /// <summary>The instance that answered: under scale-out each one reports for itself.</summary>
    public string? InstanceName { get; set; }

    /// <summary>When the answering process started, in UTC.</summary>
    public DateTimeOffset StartedAt { get; set; }

    /// <summary>
    /// The id <c>bit new</c> wrote into the project's <c>bit.json</c>, which its license names, as the build found it
    /// (See BitProjectId in Server.Shared's csproj); null when the build found none. Only in this report, which answers
    /// the app's own admins and the monitor one of them approved, so a monitor knows which project the app is.
    /// </summary>
    public Guid? ProjectId { get; set; }

    public Dictionary<string, HealthReportEntryDto> Entries { get; set; } = [];
}

public class HealthReportEntryDto
{
    public HealthCheckStatus Status { get; set; }

    /// <summary>
    /// What the check reports when it fails. Unhealthy makes /health answer 503, which takes the instance out of rotation.
    /// </summary>
    public HealthCheckStatus FailureStatus { get; set; }

    public string? Description { get; set; }

    /// <summary>
    /// How long the check took. A healthy result that is reused (See <see cref="VerifiedAt"/>) carries its own run's
    /// duration, not the cache lookup's.
    /// </summary>
    public TimeSpan Duration { get; set; }

    /// <summary>
    /// When the dependency was last really checked, for a check whose healthy result is reused for
    /// <see cref="CacheDuration"/> so probes don't each become a paid call (See AddCachedCheck). It can be well before
    /// the report. Null for a check that runs on every report.
    /// </summary>
    public DateTimeOffset? VerifiedAt { get; set; }

    /// <summary>How long a healthy result of the check is reused. Null for a check that runs on every report.</summary>
    public TimeSpan? CacheDuration { get; set; }

    public TimeSpan? Timeout { get; set; }

    /// <summary>
    /// The whole exception, inner ones included. It can carry a connection string, hence the feature this report needs,
    /// and an OAuth token always gets null here: only the app's own session reads it.
    /// </summary>
    public string? Exception { get; set; }

    public string[] Tags { get; set; } = [];

    /// <summary>
    /// What kind of dependency the check watches, such as "Platform" or "Integrations": its tag that starts with
    /// <see cref="HealthCheckCategories.TagPrefix"/>, without the prefix (the tag stays in <see cref="Tags"/> too).
    /// Null for a check registered without one.
    /// </summary>
    public string? Category { get; set; }

    /// <summary>
    /// What a page calls the check, such as "Database" for <c>AppDbContext</c>, in the app's own words (See
    /// HealthCheckDescriptions); the registration name for a check described nowhere.
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// The check's icon, a bit BlazorUI <c>BitIconName</c>: its own, or its category's (See <see cref="HealthCheckCategories.IconOf"/>).
    /// </summary>
    public string IconName { get; set; } = "";

    /// <summary>What a pass proves, such as "Opens a connection to the app's database". Null when the app says nothing.</summary>
    public string? About { get; set; }

    /// <summary>
    /// The outside service the check talks to, such as "Twilio" behind "SMS" (See HealthCheckDependencies). Null for a
    /// check that names none, and for one whose settings are missing. Like <see cref="Host"/> and <see cref="Model"/>,
    /// it is a name only, never a credential, a connection string or a user name.
    /// </summary>
    public string? Provider { get; set; }

    /// <summary>The host the check reaches, such as "smtp.example.com": the host name alone, without a port, path or query.</summary>
    public string? Host { get; set; }

    /// <summary>The model an AI check uses, such as "gpt-4.1-mini".</summary>
    public string? Model { get; set; }

    /// <summary>
    /// The check stands in for a dependency whose settings are missing (See AddNotConfiguredCheck), which asks for another
    /// fix than a failing dependency: configure it, or remove the code that uses it. It reports Healthy, as the app works
    /// without it, or Degraded, like a slow dependency does, for one whose missing settings must not go unnoticed.
    /// Set from the registration's <see cref="HealthCheckTags.NotConfigured"/> tag.
    /// </summary>
    public bool IsNotConfigured { get; set; }

    public Dictionary<string, string?> Data { get; set; } = [];
}

/// <summary>
/// Mirrors Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus, which the client doesn't reference.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<HealthCheckStatus>))]
public enum HealthCheckStatus
{
    Unhealthy = 0,
    Degraded = 1,
    Healthy = 2
}
