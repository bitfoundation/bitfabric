using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

/// <summary>
/// One environment of a project on its pill (bitfabric-internal/specs/monitoring.md, Each environment's pill says when it
/// needs reconnecting): its health, its name, and whether bit Fabric is connected to it. One that needs reconnecting is
/// still checked through its public /health (Monitoring keeps watching when the approval breaks), so its dot can say it
/// works while bit Fabric can't read its report; the plug beside it tells the two apart at a glance.
/// </summary>
public partial class ProjectEnvironmentLabel
{
    [Parameter, EditorRequired] public MonitoringDto Environment { get; set; } = default!;

    /// <summary>On a filled pill, such as the open environment's, whose own text color the plug takes.</summary>
    [Parameter] public bool OnFill { get; set; }

    /// <summary>The tone of its health (See _monitoring.scss); nothing checks a disconnected one.</summary>
    private string HealthTone => (Environment.ConnectionStatus, Environment.Health) switch
    {
        (ProjectConnectionStatus.Disconnected, _) => "tone-nodata",
        (_, ProjectHealth.Down) => "tone-down",
        (_, ProjectHealth.Degraded) => "tone-degraded",
        (_, ProjectHealth.Operational) => "tone-ok",
        _ => "tone-nodata"
    };

    /// <summary>The plug's tooltip, which also names it for a screen reader; nothing while bit Fabric reads the report.</summary>
    private string? ConnectionText => Environment.ConnectionStatus switch
    {
        ProjectConnectionStatus.ReconnectNeeded => Localizer[nameof(AppStrings.MonitoringNeedsReconnecting)].Value,
        ProjectConnectionStatus.Disconnected => Localizer[nameof(AppStrings.MonitoringDisconnected)].Value,
        _ => null
    };

    /// <summary>The colors the project's card gives the same states (See ProjectCard.StateColor).</summary>
    private BitColor? ConnectionColor => OnFill ? null
        : Environment.ConnectionStatus is ProjectConnectionStatus.ReconnectNeeded ? BitColor.SevereWarning : BitColor.SecondaryForeground;

    private string? ConnectionStyle => OnFill ? "--bit-Icon-color:currentColor" : null;
}
