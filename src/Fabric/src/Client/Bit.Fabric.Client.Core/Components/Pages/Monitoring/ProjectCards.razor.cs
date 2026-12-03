using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Monitoring;

public partial class ProjectCards
{
    [Parameter, EditorRequired] public IEnumerable<ProjectDto> Projects { get; set; } = [];

    /// <summary>The environment a project's card draws: the one needing someone, else its Production, else its first.</summary>
    private static MonitoringDto? CardOf(ProjectDto project)
        => project.Monitorings.FirstOrDefault(environment => environment.Health is ProjectHealth.Down)
           ?? project.Monitorings.FirstOrDefault(environment => environment.Health is ProjectHealth.Degraded || environment.ConnectionStatus is ProjectConnectionStatus.ReconnectNeeded)
           ?? project.Monitorings.FirstOrDefault();
}
