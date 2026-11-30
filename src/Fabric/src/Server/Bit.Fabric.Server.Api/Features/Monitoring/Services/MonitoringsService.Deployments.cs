using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Server.Api.Features.Monitoring.Services;

public partial class MonitoringsService
{
    /// <summary>How many deployments the Deployments tab shows at a time.</summary>
    public const int DeploymentsPageSize = 20;

    /// <summary>
    /// The deployments of an environment, newest first, past the <paramref name="skip"/> newest: each with its build, its
    /// template, the settings the app reported right after it and what it changed in them (bitfabric-internal/specs/monitoring.md,
    /// A project's Deployments tab). Its Deployments tab and the AI tools read them alike.
    /// </summary>
    public async Task<ProjectDeploymentsDto> GetDeployments(Guid id, int skip, int take, CancellationToken cancellationToken)
    {
        if (await dbContext.Monitorings.AnyAsync(project => project.Id == id, cancellationToken) is false)
            throw new ResourceNotFoundException(localizer[nameof(AppStrings.ResourceNotFoundException)]);

        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 100);

        // One more than asked for: the deployment before the oldest of the page, which says whether there are older ones and
        // which template that one was on.
        var deployments = await dbContext.ProjectStarts.AsNoTracking()
            .Where(start => start.MonitoringId == id && start.IsDeploy)
            .OrderByDescending(start => start.At)
            .ThenByDescending(start => start.Id)
            .Skip(skip)
            .Take(take + 1)
            .Select(start => new { start.Id, start.At, start.ApplicationVersion, start.TemplateVersion, start.Settings, start.SettingsBefore })
            .ToListAsync(cancellationToken);

        return new()
        {
            HasOlder = deployments.Count > take,
            Deployments = [.. deployments.Take(take).Select((deployment, index) => new ProjectDeploymentDto
            {
                Id = deployment.Id,
                At = deployment.At,
                ApplicationVersion = deployment.ApplicationVersion,
                TemplateVersion = deployment.TemplateVersion,
                PreviousTemplateVersion = index + 1 < deployments.Count ? deployments[index + 1].TemplateVersion : null,
                Settings = ProjectSettingsJson.Values(deployment.Settings),
                HasSettingsBefore = deployment.Settings is not null && deployment.SettingsBefore is not null,
                Changes = ProjectSettingsJson.Changes(deployment.SettingsBefore, deployment.Settings)
            })]
        };
    }
}
