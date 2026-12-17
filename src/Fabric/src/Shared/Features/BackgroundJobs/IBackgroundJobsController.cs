using Bit.Fabric.Shared.Features.BackgroundJobs.Dtos;

namespace Bit.Fabric.Shared.Features.BackgroundJobs;

/// <summary>
/// The Background jobs page's (bit Boilerplate's specs/background-jobs.md): Hangfire's jobs, read through its monitoring api and
/// paged by its storage, and what may be done to them.
/// </summary>
[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface IBackgroundJobsController : IAppController
{
    [HttpGet]
    Task<BackgroundJobsOverviewDto> GetOverview(CancellationToken cancellationToken);

    [HttpGet("{period}")]
    Task<BackgroundJobsHistoryDto> GetHistory(BackgroundJobsPeriod period, CancellationToken cancellationToken);

    /// <summary>One page of one state's jobs, newest first; enqueued jobs follow their queues in name order.</summary>
    [HttpGet("{state}/{skip}/{take}")]
    Task<PagedResponse<BackgroundJobDto>> GetJobs(BackgroundJobState state, int skip, int take, CancellationToken cancellationToken);

    /// <summary>Null once the job has expired. Its arguments carry what the job sends, so every read is logged.</summary>
    [HttpGet("{id}")]
    Task<BackgroundJobDetailsDto?> GetJob(string id, CancellationToken cancellationToken);

    [HttpGet]
    Task<List<RecurringJobDto>> GetRecurringJobs(CancellationToken cancellationToken);

    /// <summary>Puts each job back in its queue.</summary>
    [HttpPost]
    Task Retry(string[] ids, CancellationToken cancellationToken);

    [HttpPost]
    Task Delete(string[] ids, CancellationToken cancellationToken);

    /// <summary>Starts a recurring job now, leaving its schedule as it is.</summary>
    [HttpPost("{id}")]
    Task RunRecurringJob(string id, CancellationToken cancellationToken);
}
