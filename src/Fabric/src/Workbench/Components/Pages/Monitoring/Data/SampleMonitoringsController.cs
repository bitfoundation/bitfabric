using System.Globalization;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Infrastructure.Exceptions;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring.Data;

/// <summary>
/// The stand-in for bit Fabric's <see cref="IMonitoringsController"/>: the team's sample projects, the add flow's address
/// cases and approvals, and a project's locations, disconnection and removal. Empty is a team with no project yet; the
/// scenario adds an agency's six to the eight in every state.
/// </summary>
public sealed class SampleMonitoringsController(IMonitoringSampleScenario scenario, MonitoringSampleWorld world, AuthenticationStateProvider authenticationStateProvider)
    : MonitoringSampleController(scenario, world, authenticationStateProvider), IMonitoringsController
{
    public Task<List<MonitoringDto>> GetMonitorings(string? timeZone, CancellationToken cancellationToken)
    {
        var zone = MonitoringReads.ZoneOf(timeZone);

        return Load<List<MonitoringDto>>("projects", () => World.IsNewTeam
            ? []
            : World.Projects.Where(project => Scenario.HasAgency || MonitoringSamples.AgencyKeys.Contains(project.Key) is false)
                            .Select(project => MonitoringReads.Project(project, zone, World.Now))
                            .OrderBy(Rank)
                            .ToList(), () => [], cancellationToken);
    }

    /// <summary>Failing ones first, as the server lists them.</summary>
    private static int Rank(MonitoringDto project) => (project.ConnectionStatus, project.Health) switch
    {
        (_, ProjectHealth.Down) => 0,
        (_, ProjectHealth.Degraded) => 1,
        (ProjectConnectionStatus.ReconnectNeeded, _) => 2,
        (ProjectConnectionStatus.FirstChecks, _) => 3,
        (ProjectConnectionStatus.Disconnected, _) => 5,
        _ => 4
    };

    public async Task<MonitoringDetailsDto> GetMonitoring(Guid id, CancellationToken cancellationToken)
    {
        var details = await Load<MonitoringDetailsDto>("project", () => MonitoringReads.Details(World.Get(id), Scenario.TimeZone, World.Now),
            () => throw new ResourceNotFoundException(AppStrings.ResourceNotFoundException), cancellationToken);

        // The first checks come in one location at a time, each time the page looks again.
        if (World.Projects.FirstOrDefault(project => project.Id == id) is { } read)
        {
            World.RevealNextReading(read);
        }

        return details;
    }

    /// <summary>The app's own prompt, built from the sample project as the server builds it from a real one.</summary>
    public Task<TroubleshootPromptDto> GetTroubleshootPrompt(Guid id, CancellationToken cancellationToken)
    {
        var project = World.Get(id);
        var details = MonitoringReads.Details(project, Scenario.TimeZone, World.Now);
        var server = (project.ServerAddress ?? project.Address).TrimEnd('/');

        return Task.FromResult(ProjectTroubleshootPrompt.For(new(project.Name, project.Environment, project.Address, project.ServerAddress, project.TemplateVersion,
                                                                 project.ConnectionStatus, project.ConnectionProblem, server, $"{server}/oauth/token", $"{server}/bitfabric",
                                                                 project.ConnectionStatus is ProjectConnectionStatus.ReconnectNeeded ? World.Now.AddMinutes(-75) : null), details));
    }

    public Task<ProjectMapDto> GetMap(Guid id, CancellationToken cancellationToken)
        => Load<ProjectMapDto>("map", () => MonitoringReads.Map(World.Get(id), World.Now),
            () => throw new ResourceNotFoundException(AppStrings.ResourceNotFoundException), cancellationToken);

    /// <summary>A page of the sample project's deployments, as the server pages them (MonitoringsService.DeploymentsPageSize).</summary>
    public Task<ProjectDeploymentsDto> GetDeployments(Guid id, int? skip, CancellationToken cancellationToken)
        => Load("deployments", () => MonitoringReads.Deployments(World.Get(id), skip ?? 0, DeploymentsPageSize), () => new ProjectDeploymentsDto(), cancellationToken);

    /// <summary>The server's page of deployments (MonitoringsService.DeploymentsPageSize).</summary>
    private const int DeploymentsPageSize = 20;

    public Task<ProjectPerformanceDto> GetPerformance(ProjectPerformanceRequestDto request, CancellationToken cancellationToken)
        => Load("performance", () => MonitoringReads.Performance(World.Get(request.MonitoringId), request, World.Now), () => new ProjectPerformanceDto { StepMinutes = request.StepMinutes }, cancellationToken);

    public Task<AddressProbeResultDto> ProbeAddress(ProbeAddressRequestDto request, CancellationToken cancellationToken)
    {
        // Counted as one load, its wait included, so a screenshot shows what was found.
        return Scenario.Track(Probe());

        async Task<AddressProbeResultDto> Probe()
        {
            // Longer than a page load: it reads the address, its well-known file, its manifest and its server.
            await Task.Delay(700, cancellationToken);

            return await Load("probe", () => MonitoringSamples.Probe(request.Address, World.Projects),
                () => new AddressProbeResultDto { Outcome = AddressProbeOutcome.NotFound, Address = $"https://{MonitoringSamples.HostOf(request.Address)}" }, cancellationToken);
        }
    }

    public Task<StartConnectResponseDto> StartConnect(StartConnectRequestDto request, CancellationToken cancellationToken) => Save(() =>
    {
        var found = MonitoringSamples.Probe(request.Address, World.Projects);

        if (found.Outcome is not AddressProbeOutcome.Found)
            throw new BadRequestException(AppStrings.MonitoringHealthReportNotFoundAtAddress);

        if (request.ProjectId is { } projectId)
        {
            var environments = World.EnvironmentsOf(projectId).ToArray();

            if (environments.Length is 0)
                throw new ResourceNotFoundException(AppStrings.ResourceNotFoundException);

            var name = request.Environment ?? found.Environment;

            if (found.IsAlreadyAdded is false && environments.Select(environment => environment.Environment).Append(World.NameTakenMeanwhile).Contains(name, StringComparer.OrdinalIgnoreCase))
                throw new BadRequestException(string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringEnvironmentTaken, name));
        }

        return new StartConnectResponseDto { AuthorizeUrl = World.BeginApproval(found, request) };
    }, cancellationToken);

    public Task<MonitoringDto> CompleteConnect(CompleteConnectRequestDto request, CancellationToken cancellationToken)
    {
        // A load, so a view in Loading or Slow shows the wait for the first report.
        return Load<MonitoringDto>("connect", () =>
        {
            if (request.Error is not null || request.Code is null)
                throw new BadRequestException(request.Error is "access_denied"
                    ? AppStrings.MonitoringApprovalDeclined
                    : string.Format(CultureInfo.CurrentCulture, AppStrings.MonitoringAppDidNotApprove, request.Error ?? "no code"));

            return MonitoringReads.Project(World.CompleteApproval(request.State), Scenario.TimeZone, World.Now);
        }, () => throw new BadRequestException(AppStrings.MonitoringApprovalExpired), cancellationToken);
    }

    public Task<MonitoringDto> SetLocations(SetProjectLocationsRequestDto request, CancellationToken cancellationToken) => Save(() =>
    {
        var project = World.Get(request.MonitoringId);

        if (request.Locations.Any(code => NetworkLocations.Find(code) is null))
            throw new BadRequestException(AppStrings.MonitoringNoSuchNetworkLocation);

        project.Locations = [.. NetworkLocations.All.Select(location => location.Code).Where(request.Locations.Contains)];
        project.Version++;

        return MonitoringReads.Project(project, Scenario.TimeZone, World.Now);
    }, cancellationToken);

    public Task<MonitoringDto> Disconnect(Guid id, CancellationToken cancellationToken) => Save(() =>
    {
        var project = World.Get(id);
        project.ConnectionStatus = ProjectConnectionStatus.Disconnected;
        project.ConnectionProblem = null;
        project.Version++;

        return MonitoringReads.Project(project, Scenario.TimeZone, World.Now);
    }, cancellationToken);

    public Task Delete(Guid id, CancellationToken cancellationToken) => Save(() => { World.Projects.Remove(World.Get(id)); }, cancellationToken);
}
