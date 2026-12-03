using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Projects;
using Bit.Fabric.Shared.Features.Projects.Dtos;

namespace Bit.Fabric.Client.Core.Infrastructure.Services;

/// <summary>
/// What the pages get when they inject a monitoring controller: each call goes to the sample project while it answers
/// (See <see cref="MonitoringSample.Answers"/>), and to the api's own client otherwise.
/// </summary>
public abstract class MonitoringSampleSwitch<TController>(MonitoringSample sample, TController api)
    where TController : class
{
    protected async Task<TController> Pick() => await sample.Answers() ? await sample.Get<TController>() : api;
}

public sealed class MonitoringsSwitch(MonitoringSample sample, [FromKeyedServices(MonitoringSample.ApiKey)] IMonitoringsController api)
    : MonitoringSampleSwitch<IMonitoringsController>(sample, api), IMonitoringsController
{
    public async Task<List<MonitoringDto>> GetMonitorings(string? timeZone, CancellationToken cancellationToken) => await (await Pick()).GetMonitorings(timeZone, cancellationToken);
    public async Task<MonitoringDetailsDto> GetMonitoring(Guid id, CancellationToken cancellationToken) => await (await Pick()).GetMonitoring(id, cancellationToken);
    public async Task<TroubleshootPromptDto> GetTroubleshootPrompt(Guid id, CancellationToken cancellationToken) => await (await Pick()).GetTroubleshootPrompt(id, cancellationToken);
    public async Task<ProjectMapDto> GetMap(Guid id, CancellationToken cancellationToken) => await (await Pick()).GetMap(id, cancellationToken);
    public async Task<ProjectDeploymentsDto> GetDeployments(Guid id, int? skip, CancellationToken cancellationToken) => await (await Pick()).GetDeployments(id, skip, cancellationToken);
    public async Task<ProjectPerformanceDto> GetPerformance(ProjectPerformanceRequestDto request, CancellationToken cancellationToken) => await (await Pick()).GetPerformance(request, cancellationToken);
    public async Task<AddressProbeResultDto> ProbeAddress(ProbeAddressRequestDto request, CancellationToken cancellationToken) => await (await Pick()).ProbeAddress(request, cancellationToken);
    public async Task<StartConnectResponseDto> StartConnect(StartConnectRequestDto request, CancellationToken cancellationToken) => await (await Pick()).StartConnect(request, cancellationToken);
    public async Task<MonitoringDto> CompleteConnect(CompleteConnectRequestDto request, CancellationToken cancellationToken) => await (await Pick()).CompleteConnect(request, cancellationToken);
    public async Task<MonitoringDto> SetLocations(SetProjectLocationsRequestDto request, CancellationToken cancellationToken) => await (await Pick()).SetLocations(request, cancellationToken);
    public async Task<MonitoringDto> Disconnect(Guid id, CancellationToken cancellationToken) => await (await Pick()).Disconnect(id, cancellationToken);
    public async Task Delete(Guid id, CancellationToken cancellationToken) => await (await Pick()).Delete(id, cancellationToken);
}

public sealed class ProjectsSwitch(MonitoringSample sample, [FromKeyedServices(MonitoringSample.ApiKey)] IProjectsController api)
    : MonitoringSampleSwitch<IProjectsController>(sample, api), IProjectsController
{
    public async Task<List<ProjectDto>> GetProjects(string? timeZone, CancellationToken cancellationToken) => await (await Pick()).GetProjects(timeZone, cancellationToken);
    public async Task<ProjectDto> GetProject(Guid id, string? timeZone, CancellationToken cancellationToken) => await (await Pick()).GetProject(id, timeZone, cancellationToken);
    public async Task<ProjectDto> Rename(RenameProjectRequestDto request, CancellationToken cancellationToken) => await (await Pick()).Rename(request, cancellationToken);
}

public sealed class ProjectIncidentsSwitch(MonitoringSample sample, [FromKeyedServices(MonitoringSample.ApiKey)] IProjectIncidentsController api)
    : MonitoringSampleSwitch<IProjectIncidentsController>(sample, api), IProjectIncidentsController
{
    public async Task<ProjectHistoryDto> GetHistory(ProjectHistoryRequestDto request, CancellationToken cancellationToken) => await (await Pick()).GetHistory(request, cancellationToken);
    public async Task<ProjectIncidentDto[]> GetIncidents(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetIncidents(monitoringId, cancellationToken);
    public async Task<ProjectIncidentDto> Acknowledge(Guid id, CancellationToken cancellationToken) => await (await Pick()).Acknowledge(id, cancellationToken);
    public async Task<ProjectIncidentDto> PostUpdate(ProjectIncidentUpdateRequestDto request, CancellationToken cancellationToken) => await (await Pick()).PostUpdate(request, cancellationToken);
    public async Task<ProjectMaintenanceWindowDto[]> GetMaintenanceWindows(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetMaintenanceWindows(monitoringId, cancellationToken);
    public async Task<ProjectMaintenanceWindowDto> AddMaintenanceWindow(ProjectMaintenanceWindowDto window, CancellationToken cancellationToken) => await (await Pick()).AddMaintenanceWindow(window, cancellationToken);
    public async Task DeleteMaintenanceWindow(Guid id, long version, CancellationToken cancellationToken) => await (await Pick()).DeleteMaintenanceWindow(id, version, cancellationToken);
    public async Task<ProjectAlertSettingsDto> GetAlertSettings(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetAlertSettings(monitoringId, cancellationToken);
    public async Task<ProjectAlertSettingsDto> SaveAlertSettings(ProjectAlertSettingsDto settings, CancellationToken cancellationToken) => await (await Pick()).SaveAlertSettings(settings, cancellationToken);
    public async Task<ProjectAlertDto[]> SendTestAlert(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).SendTestAlert(monitoringId, cancellationToken);
    public async Task<ProjectSettingsDto> GetSettings(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetSettings(monitoringId, cancellationToken);
    public async Task<ProjectSettingsDto> SaveSettings(ProjectSettingsDto settings, CancellationToken cancellationToken) => await (await Pick()).SaveSettings(settings, cancellationToken);
}

public sealed class ProjectScansSwitch(MonitoringSample sample, [FromKeyedServices(MonitoringSample.ApiKey)] IProjectScansController api)
    : MonitoringSampleSwitch<IProjectScansController>(sample, api), IProjectScansController
{
    public async Task<ProjectScansDto> GetScans(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetScans(monitoringId, cancellationToken);
    public async Task<ProjectScanDto[]> GetHistory(ProjectScanHistoryRequestDto request, CancellationToken cancellationToken) => await (await Pick()).GetHistory(request, cancellationToken);
    public async Task<ProjectScanDto> GetScan(Guid scanId, CancellationToken cancellationToken) => await (await Pick()).GetScan(scanId, cancellationToken);
    public async Task<ProjectScansDto> RunNow(RunProjectScansRequestDto request, CancellationToken cancellationToken) => await (await Pick()).RunNow(request, cancellationToken);
    public async Task<ProjectScanSettingsDto> GetSettings(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetSettings(monitoringId, cancellationToken);
    public async Task<ProjectScanSettingsDto> SaveSettings(ProjectScanSettingsDto settings, CancellationToken cancellationToken) => await (await Pick()).SaveSettings(settings, cancellationToken);
    public async Task ReportWrong(ReportScanFindingRequestDto request, CancellationToken cancellationToken) => await (await Pick()).ReportWrong(request, cancellationToken);
}

public sealed class ProjectSlaSwitch(MonitoringSample sample, [FromKeyedServices(MonitoringSample.ApiKey)] IProjectSlaController api)
    : MonitoringSampleSwitch<IProjectSlaController>(sample, api), IProjectSlaController
{
    public async Task<ProjectSlaSettingsDto> GetSettings(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetSettings(monitoringId, cancellationToken);
    public async Task<ProjectSlaSettingsDto> SaveSettings(ProjectSlaSettingsDto settings, CancellationToken cancellationToken) => await (await Pick()).SaveSettings(settings, cancellationToken);
    public async Task<ProjectSlaReportDto> GetReport(ProjectSlaRequestDto request, CancellationToken cancellationToken) => await (await Pick()).GetReport(request, cancellationToken);
}

public sealed class StatusPagesSwitch(MonitoringSample sample, [FromKeyedServices(MonitoringSample.ApiKey)] IStatusPagesController api)
    : MonitoringSampleSwitch<IStatusPagesController>(sample, api), IStatusPagesController
{
    public async Task<StatusPageSettingsDto> GetStatusPage(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).GetStatusPage(monitoringId, cancellationToken);
    public async Task<StatusPageSettingsDto> SaveStatusPage(StatusPageSettingsDto settings, CancellationToken cancellationToken) => await (await Pick()).SaveStatusPage(settings, cancellationToken);
    public async Task<StatusPageSettingsDto> ConnectCustomHostname(ConnectCustomHostnameRequestDto request, CancellationToken cancellationToken) => await (await Pick()).ConnectCustomHostname(request, cancellationToken);
    public async Task<StatusPageSettingsDto> RefreshCustomHostname(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).RefreshCustomHostname(monitoringId, cancellationToken);
    public async Task<StatusPageSettingsDto> DisconnectCustomHostname(Guid monitoringId, CancellationToken cancellationToken) => await (await Pick()).DisconnectCustomHostname(monitoringId, cancellationToken);
    public async Task<ProjectIncidentDto> Post(StatusPostRequestDto request, CancellationToken cancellationToken) => await (await Pick()).Post(request, cancellationToken);
    public async Task<Dictionary<string, string>> DraftTranslations(DraftTranslationsRequestDto request, CancellationToken cancellationToken) => await (await Pick()).DraftTranslations(request, cancellationToken);
}

/// <summary>
/// The public status pages: the sample's own pages by their slugs, whoever is signed in, and every other page from the api.
/// The sample is resolved only for its own pages, as Server.Web also asks this controller which page a host name serves.
/// </summary>
public sealed class PublicStatusSwitch(IServiceProvider services, [FromKeyedServices(MonitoringSample.ApiKey)] IPublicStatusController api)
    : IPublicStatusController
{
    public async Task<PublicStatusDto> Get(string slug, string? language, CancellationToken cancellationToken) => await (await Pick(slug)).Get(slug, language, cancellationToken);
    public async Task<string?> SlugOf(string hostname, CancellationToken cancellationToken) => await api.SlugOf(hostname, cancellationToken);
    public async Task Follow(FollowStatusPageRequestDto request, CancellationToken cancellationToken) => await (await Pick(request.Slug)).Follow(request, cancellationToken);
    public async Task Unfollow(FollowStatusPageRequestDto request, CancellationToken cancellationToken) => await (await Pick(request.Slug)).Unfollow(request, cancellationToken);

    private async Task<IPublicStatusController> Pick(string? slug)
        => MonitoringSample.IsSampleStatusPage(slug) ? await services.GetRequiredService<MonitoringSample>().Get<IPublicStatusController>() : api;
}
