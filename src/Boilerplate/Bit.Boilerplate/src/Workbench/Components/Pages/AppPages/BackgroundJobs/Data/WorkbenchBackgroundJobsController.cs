using Boilerplate.Shared.Features.BackgroundJobs;
using Boilerplate.Shared.Features.BackgroundJobs.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;

/// <summary>
/// The stand-in for the app's <see cref="IBackgroundJobsController"/>: the jobs of <see cref="BackgroundJobsSamples"/>, paged
/// as the server pages Hangfire's lists. Retry, Delete and Run now change the view's own copy, which the Failures and Servers
/// switches build again.
/// </summary>
public sealed class WorkbenchBackgroundJobsController(WorkbenchScenarioState scenarioState)
    : WorkbenchStandIn(scenarioState, "jobs"), IBackgroundJobsController
{
    private BackgroundJobsSamples? samples;
    private (string?, string?) samplesFor;

    private BackgroundJobsSamples Samples
    {
        get
        {
            var key = (ScenarioState.Scenario.GetSwitch(BackgroundJobsSamples.FailuresSwitch), ScenarioState.Scenario.GetSwitch(BackgroundJobsSamples.ServersSwitch));

            if (samples is null || key != samplesFor)
            {
                samples = new(key.Item1, key.Item2);
                samplesFor = key;
            }

            return samples;
        }
    }

    public Task<BackgroundJobsOverviewDto> GetOverview(CancellationToken cancellationToken)
        => Load("overview", () => Samples.Overview(), () => Samples.EmptyOverview(), cancellationToken);

    public Task<BackgroundJobsHistoryDto> GetHistory(BackgroundJobsPeriod period, CancellationToken cancellationToken)
        => Load("history", () => Samples.History(period), () => BackgroundJobsSamples.EmptyHistory(period), cancellationToken);

    public Task<PagedResponse<BackgroundJobDto>> GetJobs(BackgroundJobState state, int skip, int take, bool? ascending, CancellationToken cancellationToken)
        => Load("list", () => Samples.Page(state, skip, take, ascending), () => new([], 0), cancellationToken);

    public Task<BackgroundJobDetailsDto?> GetJob(string id, CancellationToken cancellationToken)
        => Load("job", () => Samples.Find(id), () => null, cancellationToken);

    public Task<List<RecurringJobDto>> GetRecurringJobs(CancellationToken cancellationToken)
        => Load("recurring", () => Samples.Recurring(), () => Samples.NewRecurring(), cancellationToken);

    public Task Retry(string[] ids, CancellationToken cancellationToken) => Save(() => Samples.Requeue(ids), cancellationToken);

    public Task Delete(string[] ids, CancellationToken cancellationToken) => Save(() => Samples.Delete(ids), cancellationToken);

    public Task RunRecurringJob(string id, CancellationToken cancellationToken) => Save(() => Samples.Trigger(id), cancellationToken);
}
