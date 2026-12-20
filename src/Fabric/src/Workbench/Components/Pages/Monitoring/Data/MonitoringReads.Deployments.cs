using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

public static partial class MonitoringReads
{
    /// <summary>
    /// A page of a sample project's deployments, newest first, as the server builds it (MonitoringsService.GetDeployments):
    /// each with the settings read right after it and what it changed against those held before it.
    /// </summary>
    public static ProjectDeploymentsDto Deployments(SampleProject project, int skip, int take)
    {
        var newestFirst = project.Deployments.OrderByDescending(deployment => deployment.At).ToArray();
        var page = newestFirst.Skip(skip).Take(take + 1).ToArray();

        return new()
        {
            HasOlder = page.Length > take,
            Deployments = [.. page.Take(take).Select((deployment, index) => new ProjectDeploymentDto
            {
                Id = deployment.Id,
                At = deployment.At,
                ApplicationVersion = deployment.ApplicationVersion,
                TemplateVersion = deployment.TemplateVersion,
                PreviousTemplateVersion = index + 1 < page.Length ? page[index + 1].TemplateVersion : null,
                Settings = ProjectSettingsJson.Values(deployment.Settings),
                HasSettingsBefore = deployment.Settings is not null && deployment.SettingsBefore is not null,
                Changes = ProjectSettingsJson.Changes(deployment.SettingsBefore, deployment.Settings)
            })]
        };
    }
}
