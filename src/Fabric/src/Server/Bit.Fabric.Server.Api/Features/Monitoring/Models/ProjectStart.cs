using Bit.Fabric.Server.Api.Features.Tenants;

namespace Bit.Fabric.Server.Api.Features.Monitoring.Models;

/// <summary>
/// A start of the app's process, seen as the report's start time moving on for an instance: with a new build it is a
/// deployment, with the same one a restart (bitfabric-internal/specs/monitoring.md, Deployments and restarts).
/// </summary>
public partial class ProjectStart : ITenantAware
{
    public Guid Id { get; set; }

    public Guid MonitoringId { get; set; }

    public ProjectMonitoring? Monitoring { get; set; }

    public Guid TenantId { get; set; }

    public Tenant? Tenant { get; set; }

    /// <summary>When the process started, as its report says.</summary>
    public DateTimeOffset At { get; set; }

    [Required, MaxLength(200)]
    public string? ApplicationVersion { get; set; }

    [MaxLength(200)]
    public string? InstanceName { get; set; }

    public bool IsDeploy { get; set; }

    /// <summary>
    /// For a deployment: the bit platform template version the app's metadata named once it was out (See
    /// ProjectMonitoring.TemplateVersion), so an upgrade of the template shows on its deployment.
    /// </summary>
    [MaxLength(32)]
    public string? TemplateVersion { get; set; }

    /// <summary>
    /// For a deployment: what the app's <c>/bitfabric/v1/settings</c> said right after it, as it said it (See
    /// BitFabricSettingsDto), read in the round that saw it (bitfabric-internal/specs/monitoring.md, A project's Deployments
    /// tab). Null when bit Fabric couldn't read them, and for a deployment it saw before it read settings.
    /// </summary>
    public string? Settings { get; set; }

    /// <summary>
    /// The settings bit Fabric held just before it (See ProjectMonitoring.Settings): what <see cref="Settings"/> is compared
    /// with to tell what the deployment changed, even when the deployment before it has none of its own. Null when it held none.
    /// </summary>
    public string? SettingsBefore { get; set; }
}
