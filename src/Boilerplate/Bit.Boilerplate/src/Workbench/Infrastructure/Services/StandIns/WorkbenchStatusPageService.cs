using System.Net;
using System.Text;
using Boilerplate.Client.Core;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The app's status page in a view: an incident or a planned maintenance as the Theme page's Overlay switch says, and all
/// well otherwise. The answer is written here, so nothing goes out to the address.
/// </summary>
public sealed class WorkbenchStatusPageService(ClientCoreSettings settings,
                                               TimeProvider timeProvider,
                                               ILogger<StatusPageService> logger,
                                               WorkbenchScenarioState scenarioState,
                                               IStringLocalizer<WorkbenchStrings> localizer) : StatusPageService(settings, timeProvider, logger)
{
    public const string SampleUrl = "https://status.example.com/api/v2/summary.json";

    public const string Outage = "outage";
    public const string Maintenance = "maintenance";

    private readonly TimeProvider timeProvider = timeProvider;

    protected override HttpClient CreateHttpClient() => new(new Answer(JsonSerializer.Serialize(Summary(), StatusPageSummaryJsonContext.Default.StatusPageSummary)));

    private StatusPageSummary Summary()
    {
        var now = timeProvider.GetUtcNow();

        return scenarioState.Scenario.GetSwitch(ThemePage.OverlaySwitch) switch
        {
            Outage => new()
            {
                Incidents =
                [
                    new()
                    {
                        Id = Outage, Name = localizer[nameof(WorkbenchStrings.StatusSampleOutage)], Status = "identified", Impact = "major", StartedAt = now.AddMinutes(-42),
                        IncidentUpdates = [new() { Status = "identified", Body = localizer[nameof(WorkbenchStrings.StatusSampleOutageUpdate)], CreatedAt = now.AddMinutes(-6) }]
                    }
                ]
            },
            Maintenance => new()
            {
                ScheduledMaintenances =
                [
                    new()
                    {
                        Id = Maintenance, Name = localizer[nameof(WorkbenchStrings.StatusSampleMaintenance)], Status = "scheduled", ScheduledFor = now.AddHours(5), ScheduledUntil = now.AddHours(6),
                        IncidentUpdates = [new() { Status = "scheduled", Body = localizer[nameof(WorkbenchStrings.StatusSampleMaintenanceUpdate)], CreatedAt = now.AddHours(-20) }]
                    }
                ]
            },
            _ => new()
        };
    }

    private sealed class Answer(string json) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json"), RequestMessage = request });
    }
}
