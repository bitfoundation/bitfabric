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
/// list so every state is seen.
/// </summary>
public sealed class SampleProjectsController(IMonitoringSampleScenario scenario, MonitoringSampleWorld world, AuthenticationStateProvider authenticationStateProvider,
    IMonitoringsController monitorings)
    : MonitoringSampleController(scenario, world, authenticationStateProvider), IProjectsController
{
    public async Task<List<ProjectDto>> GetProjects(string? timeZone, CancellationToken cancellationToken)
    {
        var environments = await monitorings.GetMonitorings(timeZone, cancellationToken);

        return [.. environments.GroupBy(environment => environment.ProjectId).Select((group, index) => new ProjectDto
        {
            Id = group.Key,
            Name = group.First().ProjectName,
            BitProjectId = index % 5 is 4 ? null : group.Key,
            // Production first, as the server orders them, so the card is drawn from it however the others are doing.
            Monitorings = [.. group.OrderBy(environment => string.Equals(environment.Environment, "Production", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
                                   .ThenBy(environment => environment.Environment, StringComparer.CurrentCultureIgnoreCase)],
            License = LicenseOf(index, World.Now),
            CreatedOn = group.Min(environment => environment.CreatedOn)
        })];
    }

    public async Task<ProjectDto> GetProject(Guid id, string? timeZone, CancellationToken cancellationToken)
        => (await GetProjects(timeZone, cancellationToken)).FirstOrDefault(project => project.Id == id)
           ?? throw new ResourceNotFoundException(AppStrings.ResourceNotFoundException);

    public async Task<ProjectDto> Rename(RenameProjectRequestDto request, CancellationToken cancellationToken)
    {
        await Save(() =>
        {
            foreach (var environment in World.Projects.Where(project => (project.ProjectId ?? project.Id) == request.Id))
            {
                environment.Name = request.Name!;
            }
        }, cancellationToken);

        return await GetProject(request.Id, null, cancellationToken);
    }

    /// <summary>Every state the Licenses tab draws, one after the other down the list.</summary>
    private static ProjectLicenseDto LicenseOf(int index, DateTimeOffset now) => (index % 5) switch
    {
        0 => new() { Kind = ProjectLicenseKind.Licensed, State = LicenseState.InForce, Until = now.AddDays(300), LicenseId = Guid.NewGuid() },
        1 => new() { Kind = ProjectLicenseKind.Trial, Until = now.AddDays(18) },
        2 => new() { Kind = ProjectLicenseKind.Licensed, State = LicenseState.EndingSoon, Until = now.AddDays(12), LicenseId = Guid.NewGuid() },
        3 => new() { Kind = ProjectLicenseKind.TrialEnded, Until = now.AddDays(-3) },
        _ => new() { Kind = ProjectLicenseKind.Unknown }
    };
}
