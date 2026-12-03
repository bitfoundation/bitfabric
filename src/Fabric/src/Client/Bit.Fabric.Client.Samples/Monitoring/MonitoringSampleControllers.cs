using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Projects;

namespace Bit.Fabric.Client.Samples.Monitoring;

/// <summary>
/// The sample's controllers as the app hands them a visitor's calls (Client.Core's MonitoringSample): one world of the
/// visitor's sample, read at once, which the visitor's changes stay in until the app reloads.
/// </summary>
public sealed class MonitoringSampleControllers
{
    private readonly Dictionary<Type, object> controllers;

    public MonitoringSampleControllers(Func<TimeZoneInfo> timeZone, AuthenticationStateProvider authenticationStateProvider)
    {
        var scenario = new MonitoringSampleScenario(timeZone);
        World = MonitoringSampleWorld.ForVisitors();

        var monitorings = new SampleMonitoringsController(scenario, World, authenticationStateProvider);

        controllers = new()
        {
            [typeof(IMonitoringsController)] = monitorings,
            [typeof(IProjectsController)] = new SampleProjectsController(scenario, World, authenticationStateProvider, monitorings),
            [typeof(IProjectIncidentsController)] = new SampleProjectIncidentsController(scenario, World, authenticationStateProvider),
            [typeof(IProjectScansController)] = new SampleProjectScansController(scenario, World, authenticationStateProvider),
            [typeof(IProjectSlaController)] = new SampleProjectSlaController(scenario, World, authenticationStateProvider),
            [typeof(IStatusPagesController)] = new SampleStatusPagesController(scenario, World, authenticationStateProvider),
            [typeof(IPublicStatusController)] = new SamplePublicStatusController(scenario, World, authenticationStateProvider)
        };
    }

    public MonitoringSampleWorld World { get; }

    public TController Get<TController>() where TController : class => (TController)Get(typeof(TController));

    public object Get(Type controller) => controllers[controller];

    /// <summary>A file the pages download by address rather than through a controller, such as a history export; null for any other address.</summary>
    public (byte[] Content, string ContentType, string FileName)? Export(string path)
    {
        var segments = path.Trim('/').Split('/');

        if (path.TrimStart('/').StartsWith(IMonitoringsController.ExportHistoryUri, StringComparison.OrdinalIgnoreCase)
            && segments is [.., var id, var format] && Guid.TryParse(id, out var monitoringId)
            && World.Projects.FirstOrDefault(project => project.Id == monitoringId) is { } project)
            return format is "json"
                ? (MonitoringExports.HistoryJson(project), "application/json", MonitoringExports.FileNameOf(project, "history", "json"))
                : (MonitoringExports.HistoryCsv(project), "text/csv", MonitoringExports.FileNameOf(project, "history", "csv"));

        var isCsv = path.TrimStart('/').StartsWith(IProjectSlaController.ExportCsvUri, StringComparison.OrdinalIgnoreCase);
        var isPdf = path.TrimStart('/').StartsWith(IProjectSlaController.ExportPdfUri, StringComparison.OrdinalIgnoreCase);

        if ((isCsv || isPdf) && segments is [.., var slaId, var yearText, var monthText]
            && Guid.TryParse(slaId, out var slaMonitoringId) && int.TryParse(yearText, out var year) && int.TryParse(monthText, out var month) && month is >= 1 and <= 12
            && World.Projects.FirstOrDefault(project => project.Id == slaMonitoringId) is { } slaProject)
            return isPdf
                ? (MonitoringExports.SlaPdf(slaProject, year, month), "application/pdf", MonitoringExports.FileNameOf(slaProject, $"sla-{year:D4}-{month:D2}", "pdf"))
                : (MonitoringExports.SlaCsv(slaProject, year, month), "text/csv", MonitoringExports.FileNameOf(slaProject, $"sla-{year:D4}-{month:D2}", "csv"));

        return null;
    }
}
