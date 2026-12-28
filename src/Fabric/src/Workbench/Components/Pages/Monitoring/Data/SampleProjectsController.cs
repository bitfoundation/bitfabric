using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Projects;
using Bit.Fabric.Shared.Features.Projects.Dtos;
using Bit.Fabric.Shared.Infrastructure.Exceptions;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

/// <summary>
/// The stand-in for bit Fabric's <see cref="IProjectsController"/>: the sample world's environments, gathered into their
/// projects the way the server does, each with a license in one of the states the Licenses tab shows, by its place in the
/// list so every state is seen, and one project the team licensed on the license page, whose app isn't watched yet.
/// </summary>
public sealed class SampleProjectsController(IMonitoringSampleScenario scenario, MonitoringSampleWorld world, AuthenticationStateProvider authenticationStateProvider,
    IMonitoringsController monitorings)
    : MonitoringSampleController(scenario, world, authenticationStateProvider), IProjectsController
{
    /// <summary>The project without an environment, as licensing one makes it.</summary>
    public static readonly Guid UnwatchedProjectId = MonitoringNoise.IdOf("project:taskbloom");

    public async Task<List<ProjectDto>> GetProjects(string? timeZone, CancellationToken cancellationToken)
    {
        var environments = await monitorings.GetMonitorings(timeZone, cancellationToken);

        List<ProjectDto> projects = [.. environments.GroupBy(environment => environment.ProjectId).Select((group, index) => new ProjectDto
        {
            Id = group.Key,
            Name = group.First().ProjectName,
            BitProjectId = index % 8 is 4 ? null : group.Key,
            // Production first, as the server orders them, so the card is drawn from it however the others are doing.
            Monitorings = [.. group.OrderBy(environment => string.Equals(environment.Environment, "Production", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                                   .ThenBy(environment => environment.Environment, StringComparer.CurrentCultureIgnoreCase)],
            License = LicenseOf(index, World.Now),
            CreatedOn = group.Min(environment => environment.CreatedOn)
        })];

        if (projects.Count > 0)
        {
            projects.Add(new() { Id = UnwatchedProjectId, Name = "Taskbloom", BitProjectId = UnwatchedProjectId, License = LicenseOf(0, World.Now), CreatedOn = World.Now.AddDays(-65) });
        }

        return projects;
    }

    public async Task<ProjectDto> GetProject(Guid id, string? timeZone, CancellationToken cancellationToken)
        => (await GetProjects(timeZone, cancellationToken)).FirstOrDefault(project => project.Id == id)
           ?? throw new ResourceNotFoundException(AppStrings.ResourceNotFoundException);

    public async Task<ProjectDto> Rename(RenameProjectRequestDto request, CancellationToken cancellationToken)
    {
        await Save(() =>
        {
            foreach (var environment in World.EnvironmentsOf(request.Id))
            {
                environment.Name = request.Name!;
            }
        }, cancellationToken);

        return await GetProject(request.Id, null, cancellationToken);
    }

    /// <summary>Every state the Licenses tab draws, one after the other down the list.</summary>
    private static ProjectLicenseDto LicenseOf(int index, DateTimeOffset now) => (index % 8) switch
    {
        0 => Dated(ProjectLicenseKind.Licensed, now.AddDays(300), LicenseState.InForce),
        1 => Dated(ProjectLicenseKind.Trial, now.AddDays(18)),
        2 => Dated(ProjectLicenseKind.Licensed, now.AddDays(12), LicenseState.EndingSoon),
        3 => Dated(ProjectLicenseKind.TrialEnded, now.AddDays(-3)),
        4 => new() { Kind = ProjectLicenseKind.Unknown },
        5 => Dated(ProjectLicenseKind.Licensed, now.AddDays(-6), LicenseState.InGrace),
        6 => Dated(ProjectLicenseKind.LicenseEnded, now.AddDays(-40), LicenseState.Ended),
        _ => new() { Kind = ProjectLicenseKind.None }
    };

    /// <summary>A trial or a license, which each name a first commit.</summary>
    private static ProjectLicenseDto Dated(ProjectLicenseKind kind, DateTimeOffset until, LicenseState? state = null)
        => new() { Kind = kind, State = state, Until = until, LicenseId = state is null ? null : Guid.NewGuid(), FirstCommit = "4be1f0c9d27a5538e6a1c04f7b92d3e85a6c1f07" };
}
