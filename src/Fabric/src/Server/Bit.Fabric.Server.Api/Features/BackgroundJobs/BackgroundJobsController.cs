using System.Reflection;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;
using Bit.Fabric.Shared.Features.BackgroundJobs;
using Bit.Fabric.Shared.Features.BackgroundJobs.Dtos;
using AppRecurringJobDto = Bit.Fabric.Shared.Features.BackgroundJobs.Dtos.RecurringJobDto;

namespace Bit.Fabric.Server.Api.Features.BackgroundJobs;

/// <summary>
/// The Background jobs page's (bit Boilerplate's specs/background-jobs.md): Hangfire's jobs read through its monitoring api,
/// whichever storage keeps them, and paged by that storage. Global admins only (<see cref="AppFeatures.System.Jobs_Manage"/>).
/// </summary>
[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
[Authorize(Policy = AppFeatures.System.Jobs_Manage)]
public partial class BackgroundJobsController : AppControllerBase, IBackgroundJobsController
{
    private const int MaxTake = 100;

    [AutoInject] private JobStorage jobStorage = default!;
    [AutoInject] private IBackgroundJobClient backgroundJobClient = default!;
    [AutoInject] private IRecurringJobManager recurringJobManager = default!;
    [AutoInject] private ILogger<BackgroundJobsController> logger = default!;

    private sealed record JobsList(long Total, Func<int, int, List<BackgroundJobDto>> Read);

    [HttpGet]
    public Task<BackgroundJobsOverviewDto> GetOverview(CancellationToken cancellationToken)
    {
        var monitoring = jobStorage.GetMonitoringApi();
        var statistics = monitoring.GetStatistics();

        return Task.FromResult(new BackgroundJobsOverviewDto
        {
            Enqueued = statistics.Enqueued,
            Scheduled = statistics.Scheduled,
            Processing = statistics.Processing,
            // The lists the page shows under these two, not the counters of every job that ever got there.
            Succeeded = monitoring.SucceededListCount(),
            Failed = statistics.Failed,
            Deleted = monitoring.DeletedListCount(),
            Recurring = statistics.Recurring,
            Retries = statistics.Retries ?? 0,
            Queues = [.. monitoring.Queues().OrderBy(queue => queue.Name, StringComparer.Ordinal).Select(queue => new BackgroundJobQueueDto
            {
                Name = queue.Name,
                Length = queue.Length,
                Fetched = queue.Fetched ?? 0
            })],
            Servers = [.. monitoring.Servers().OrderBy(server => server.Name, StringComparer.Ordinal).Select(server => new BackgroundJobServerDto
            {
                Name = server.Name,
                Workers = server.WorkersCount,
                Queues = [.. server.Queues],
                StartedAt = HangfireText.Utc(server.StartedAt)!.Value,
                Heartbeat = HangfireText.Utc(server.Heartbeat)
            })]
        });
    }

    [HttpGet("{period}")]
    public Task<BackgroundJobsHistoryDto> GetHistory(BackgroundJobsPeriod period, CancellationToken cancellationToken)
    {
        var monitoring = jobStorage.GetMonitoringApi();
        var byHour = period is BackgroundJobsPeriod.Day;

        DateTime Bucket(DateTime at) => byHour ? new(at.Year, at.Month, at.Day, at.Hour, 0, 0, DateTimeKind.Utc) : new(at.Year, at.Month, at.Day, 0, 0, 0, DateTimeKind.Utc);

        var succeeded = (byHour ? monitoring.HourlySucceededJobs() : monitoring.SucceededByDatesCount()).ToDictionary(pair => Bucket(pair.Key), pair => pair.Value);
        var failed = (byHour ? monitoring.HourlyFailedJobs() : monitoring.FailedByDatesCount()).ToDictionary(pair => Bucket(pair.Key), pair => pair.Value);
        DateTime[] starts = [.. succeeded.Keys.Union(failed.Keys).Order()];

        return Task.FromResult(new BackgroundJobsHistoryDto
        {
            Starts = [.. starts.Select(start => new DateTimeOffset(start.Ticks, TimeSpan.Zero))],
            Succeeded = [.. starts.Select(start => succeeded.GetValueOrDefault(start))],
            Failed = [.. starts.Select(start => failed.GetValueOrDefault(start))]
        });
    }

    [HttpGet("{state}/{skip}/{take}")]
    public Task<PagedResponse<BackgroundJobDto>> GetJobs(BackgroundJobState state, int skip, int take, bool? ascending, CancellationToken cancellationToken)
    {
        skip = Math.Max(skip, 0);
        take = Math.Clamp(take, 1, MaxTake);

        var list = ListOf(jobStorage.GetMonitoringApi(), state);
        List<BackgroundJobDto> items;

        if (ascending is null || ascending == IsAscending(list))
        {
            items = list.Read(skip, take);
        }
        else
        {
            // The storage pages from one end only, so the other order reads the page as far from the far end and turns it around.
            var end = list.Total - skip;
            var start = Math.Max(0, end - take);

            items = end <= 0 ? [] : list.Read((int)start, (int)(end - start));
            items.Reverse();
        }

        return Task.FromResult(new PagedResponse<BackgroundJobDto>([.. items], list.Total));
    }

    [HttpGet("{id}")]
    public Task<BackgroundJobDetailsDto?> GetJob(string id, CancellationToken cancellationToken)
    {
        var details = jobStorage.GetMonitoringApi().JobDetails(id);

        if (details is null)
            return Task.FromResult<BackgroundJobDetailsDto?>(null);

        // A job's arguments carry what it sends, such as a sign-in code in an email's body.
        logger.LogInformation("{UserId} read the arguments of background job {JobId}.", User.GetUserId(), id);

        var history = (details.History ?? []).OrderByDescending(change => change.CreatedAt).ToList();

        return Task.FromResult<BackgroundJobDetailsDto?>(new()
        {
            Id = id,
            Name = HangfireText.NameOf(details.Job, details.InvocationData),
            State = history.FirstOrDefault() is { } current ? Parse(current.StateName) : null,
            Queue = history.FirstOrDefault(change => change.StateName == EnqueuedState.StateName)?.Data is { } enqueued && enqueued.TryGetValue("Queue", out var queue)
                ? queue
                : QueueOf(details.Job),
            CreatedAt = HangfireText.Utc(details.CreatedAt),
            ExpireAt = HangfireText.Utc(details.ExpireAt),
            Arguments = details.Job?.Args.Select(HangfireText.FormatArgument).ToArray() ?? [],
            History = [.. history.Select(change => new BackgroundJobStateChangeDto
            {
                State = change.StateName,
                At = HangfireText.Utc(change.CreatedAt)!.Value,
                Reason = change.Reason,
                Data = change.Data?.ToDictionary(pair => pair.Key, pair => (string?)pair.Value) ?? []
            })],
            LoadError = details.LoadException?.InnerException?.Message ?? details.LoadException?.Message
        });
    }

    [HttpGet]
    public Task<List<AppRecurringJobDto>> GetRecurringJobs(CancellationToken cancellationToken)
    {
        using var connection = jobStorage.GetConnection();

        return Task.FromResult<List<AppRecurringJobDto>>([.. connection.GetRecurringJobs().OrderBy(job => job.Id, StringComparer.Ordinal).Select(job => new AppRecurringJobDto
        {
            Id = job.Id,
            Name = HangfireText.NameOf(job.Job, null),
            Cron = job.Cron,
            TimeZone = job.TimeZoneId,
            Queue = job.Queue,
            LastExecution = HangfireText.Utc(job.LastExecution),
            LastJobId = job.LastJobId,
            LastJobState = job.LastJobState,
            NextExecution = HangfireText.Utc(job.NextExecution),
            Error = job.Error ?? job.LoadException?.InnerException?.Message ?? job.LoadException?.Message
        })]);
    }

    [HttpPost]
    public Task Retry(string[] ids, CancellationToken cancellationToken)
    {
        foreach (var id in ids)
        {
            backgroundJobClient.Requeue(id);
        }

        logger.LogInformation("{UserId} put background jobs {JobIds} back in their queues.", User.GetUserId(), ids);

        return Task.CompletedTask;
    }

    [HttpPost]
    public Task Delete(string[] ids, CancellationToken cancellationToken)
    {
        foreach (var id in ids)
        {
            backgroundJobClient.Delete(id);
        }

        logger.LogInformation("{UserId} deleted background jobs {JobIds}.", User.GetUserId(), ids);

        return Task.CompletedTask;
    }

    [HttpPost("{id}")]
    public Task RunRecurringJob(string id, CancellationToken cancellationToken)
    {
        recurringJobManager.Trigger(id);

        logger.LogInformation("{UserId} ran recurring job {RecurringJobId} now.", User.GetUserId(), id);

        return Task.CompletedTask;
    }

    /// <summary>A state's list as the storage pages it; the enqueued jobs of every queue, one queue after another in name order.</summary>
    private static JobsList ListOf(IMonitoringApi monitoring, BackgroundJobState state)
    {
        BackgroundJobDto Row(string id, Job? job, InvocationData? invocationData, DateTime? at, string? queue = null) => new()
        {
            Id = id,
            State = state,
            Name = HangfireText.NameOf(job, invocationData),
            Queue = queue ?? QueueOf(job),
            At = HangfireText.Utc(at)
        };

        return state switch
        {
            BackgroundJobState.Enqueued => EnqueuedList(monitoring, Row),
            BackgroundJobState.Scheduled => new(monitoring.ScheduledCount(), (from, count) =>
                [.. monitoring.ScheduledJobs(from, count).Select(pair => Row(pair.Key, pair.Value.Job, pair.Value.InvocationData, pair.Value.EnqueueAt))]),
            BackgroundJobState.Processing => new(monitoring.ProcessingCount(), (from, count) =>
                [.. monitoring.ProcessingJobs(from, count).Select(pair => Row(pair.Key, pair.Value.Job, pair.Value.InvocationData, pair.Value.StartedAt))]),
            BackgroundJobState.Succeeded => new(monitoring.SucceededListCount(), (from, count) =>
                [.. monitoring.SucceededJobs(from, count).Select(pair =>
                {
                    var row = Row(pair.Key, pair.Value.Job, pair.Value.InvocationData, pair.Value.SucceededAt);
                    row.Duration = pair.Value.TotalDuration is { } total ? TimeSpan.FromMilliseconds(total) : null;
                    return row;
                })]),
            BackgroundJobState.Failed => new(monitoring.FailedCount(), (from, count) =>
                [.. monitoring.FailedJobs(from, count).Select(pair =>
                {
                    var row = Row(pair.Key, pair.Value.Job, pair.Value.InvocationData, pair.Value.FailedAt);
                    row.Error = pair.Value.ExceptionType is { Length: > 0 } type ? $"{type[(type.LastIndexOf('.') + 1)..]}: {pair.Value.ExceptionMessage}" : pair.Value.ExceptionMessage;
                    return row;
                })]),
            _ => new(monitoring.DeletedListCount(), (from, count) =>
                [.. monitoring.DeletedJobs(from, count).Select(pair => Row(pair.Key, pair.Value.Job, pair.Value.InvocationData, pair.Value.DeletedAt))])
        };
    }

    private static JobsList EnqueuedList(IMonitoringApi monitoring, Func<string, Job?, InvocationData?, DateTime?, string?, BackgroundJobDto> row)
    {
        var queues = monitoring.Queues().OrderBy(queue => queue.Name, StringComparer.Ordinal).Select(queue => (queue.Name, queue.Length)).ToArray();

        return new(queues.Sum(queue => queue.Length), (from, count) =>
        {
            List<BackgroundJobDto> page = [];
            long offset = 0;

            foreach (var (name, length) in queues)
            {
                if (page.Count >= count)
                    break;

                if (from < offset + length)
                {
                    var start = (int)Math.Max(0, from - offset);
                    page.AddRange(monitoring.EnqueuedJobs(name, start, count - page.Count)
                        .Select(pair => row(pair.Key, pair.Value.Job, pair.Value.InvocationData, pair.Value.EnqueuedAt, name)));
                }

                offset += length;
            }

            return page;
        });
    }

    /// <summary>Whether the storage keeps a state's list from its earliest time to its latest, told from its two ends.</summary>
    private static bool IsAscending(JobsList list)
    {
        if (list.Total < 2)
            return true;

        var first = list.Read(0, 1).FirstOrDefault()?.At;
        var last = list.Read((int)list.Total - 1, 1).FirstOrDefault()?.At;

        return first is null || last is null || first <= last;
    }

    private static string QueueOf(Job? job)
        => job?.Queue
           ?? job?.Method.GetCustomAttribute<QueueAttribute>()?.Queue
           ?? job?.Type.GetCustomAttribute<QueueAttribute>()?.Queue
           ?? EnqueuedState.DefaultQueue;

    private static BackgroundJobState? Parse(string? stateName) => Enum.TryParse<BackgroundJobState>(stateName, ignoreCase: true, out var state) ? state : null;
}
