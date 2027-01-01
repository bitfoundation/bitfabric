using Bit.Fabric.Server.Api.Features.Monitoring.Models;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Server.Api.Features.Monitoring.Services;

public static class WatchedProjects
{
    extension(IQueryable<ProjectMonitoring> projects)
    {
        /// <summary>The projects bit Fabric still checks: their team didn't disconnect them, and is neither closed nor turned off.</summary>
        public IQueryable<ProjectMonitoring> Watched()
            => projects.Where(project => project.ConnectionStatus != ProjectConnectionStatus.Disconnected && project.Tenant!.IsActive);
    }
}
