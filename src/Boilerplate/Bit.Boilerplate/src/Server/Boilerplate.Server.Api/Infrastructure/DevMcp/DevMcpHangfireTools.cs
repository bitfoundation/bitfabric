//+:cnd:noEmit
using System.ComponentModel;
using Hangfire.Storage;
using Hangfire.Storage.Monitoring;
using ModelContextProtocol.Server;
using Boilerplate.Server.Api.Features.BackgroundJobs;

namespace Boilerplate.Server.Api.Infrastructure.DevMcp;

[Authorize(Policy = AppFeatures.System.DevTools_Use)]
public partial class DevMcpHangfireTools
{
    [AutoInject] private JobStorage jobStorage = default!;
    [AutoInject] private ServerApiSettings settings = default!;
    [AutoInject] private AppDbContext db = default!;

    [McpServerTool(Name = nameof(GetHangfireStats), Title = "Count the background jobs by state", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Returns Hangfire job counts by state via JobStorage.GetMonitoringApi, not by querying Hangfire tables. Correct wherever this deployment stores its jobs. Recurring-job count is included. This is read-only: it cannot enqueue, retry, delete or trigger jobs.")]
    public string GetHangfireStats()
    {
        var monitoring = jobStorage.GetMonitoringApi();
        var stats = monitoring.GetStatistics();
        var queues = monitoring.Queues().Select(queue => new
        {
            queue.Name,
            queue.Length,
            Fetched = queue.Fetched ?? 0
        });

        return DevMcpJson.Serialize(new
        {
            stats.Enqueued,
            stats.Failed,
            stats.Processing,
            stats.Scheduled,
            stats.Succeeded,
            stats.Deleted,
            stats.Recurring,
            stats.Servers,
            stats.Retries,
            Queues = queues,
            IsolatedStorage = settings.Hangfire?.UseIsolatedStorage is true,
            JobExpiration = settings.Hangfire?.JobExpiration.ToString()
        });
    }

    [McpServerTool(Name = nameof(ListHangfireJobs), Title = "List the background jobs in one state", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists Hangfire jobs in one state with paging, via IMonitoringApi. State must be one of: succeeded, failed, scheduled, processing, enqueued, deleted, any. Optional argumentContains matches any argument as text. Optional fromUtc/toUtc filter on the state's timestamp, which for a scheduled job is when it will run. A succeeded job disappears after Hangfire.JobExpiration (see GetDeploymentInfo). Failed jobs do not expire. A mail or text message that ran out of tries ends as deleted, and one its provider refused ends as succeeded, so look under any for one that never arrived, and take neither state as proof that it was sent. Does not enqueue, retry, delete or trigger jobs. Default queue is used when listing enqueued jobs if queue is omitted. Naming one state with no argumentContains/fromUtc/toUtc is the cheap call: the storage pages it and only that page is read, in the storage's own order. Any filter, and state=any, instead scan the newest 500 of each state and page what matched - so a job older than that window is not found this way; narrow the state, or use GetHangfireJob when you know the id. Scanned in the result says which of the two happened. The list leaves out the jobs' arguments: read one job's with GetHangfireJob. When Hangfire's storage is a database, waiting jobs can be missing from enqueued, while GetHangfireStats counts them right.")]
    public async Task<string> ListHangfireJobs(
        [Required, Description("succeeded | failed | scheduled | processing | enqueued | deleted | any")] string state,
        [Description("0-based offset")] int from = 0,
        [Description("Page size, capped at 50")] int take = 25,
        [Description("Substring matched against every job argument")] string? argumentContains = null,
        [Description("Inclusive lower bound on the state's timestamp, UTC")] DateTimeOffset? fromUtc = null,
        [Description("Inclusive upper bound on the state's timestamp, UTC")] DateTimeOffset? toUtc = null,
        [Description("Hangfire queue name; only used for enqueued")] string? queue = null,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, DevMcpLimits.HangfireMaxTake);
        from = Math.Max(from, 0);

        var scanned = DevMcpHangfireReader.IsAnyState(state)
                      || string.IsNullOrWhiteSpace(argumentContains) is false
                      || fromUtc is not null
                      || toUtc is not null;

        try
        {
            var monitoring = jobStorage.GetMonitoringApi();
            DevMcpHangfireReader.HangfireJobRow[] rows;

            if (scanned is false)
            {
                // The storage pages one state itself, so exactly this page is read and deserialized - nothing else.
                rows = [.. DevMcpHangfireReader.ReadJobs(monitoring, state, queue, from, take)];
            }
            else
            {
                // Hangfire can search neither arguments nor timestamps, and "any" has to merge its six lists before it
                // can order them, so both are scanned in memory. HangfireFilterScanCap is what bounds that scan, and
                // therefore also what makes a job older than the window invisible here.
                rows = [.. DevMcpHangfireReader.StatesOf(state)
                    .SelectMany(one => DevMcpHangfireReader.ReadJobs(monitoring, one, queue, 0, DevMcpLimits.HangfireFilterScanCap))
                    .Where(job => DevMcpHangfireReader.Matches(job, argumentContains, fromUtc, toUtc))
                    .OrderByDescending(job => job.At ?? DateTimeOffset.MinValue)
                    // A job caught mid-transition is in two of the six snapshots; the newest wins.
                    .DistinctBy(job => job.Id)
                    .Skip(from)
                    .Take(take)];
            }

            if (rows.Length > 0)
            {
                await AuditJobsRead(id: null, string.Join(", ", rows.Select(job => HangfireText.NameOf(job.Job, null)).OfType<string>().Distinct()), cancellationToken,
                    [new("Jobs", null, string.Join(", ", rows.Select(job => job.Id)))]);
            }

            return DevMcpJson.Serialize(new
            {
                State = state.Trim(),
                From = from,
                Take = take,
                Count = rows.Length,
                Scanned = scanned ? DevMcpLimits.HangfireFilterScanCap : (int?)null,
                Jobs = rows.Select(job => new
                {
                    job.Id,
                    job.State,
                    Method = job.Job is null ? null : $"{job.Job.Type.FullName}.{job.Job.Method.Name}",
                    job.At,
                    job.Exception
                }),
                Note = "Succeeded and deleted jobs expire after Hangfire.JobExpiration and then cannot be retrieved."
            });
        }
        catch (InvalidOperationException exception)
        {
            return DevMcpJson.Serialize(new { Error = exception.Message });
        }
    }

    [McpServerTool(Name = nameof(GetHangfireJob), Title = "Show one background job", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Fetches one Hangfire job by id, including method, arguments, state history and, for a failed job, the exception. Arguments are returned verbatim and unredacted, so a mail job's recipient and rendered body - one-time codes and sign-in links included - are visible. That is what this tool is for, and it is why the whole endpoint is global-admin only and every read of a job is in the activity log. Returns not-found if the job has expired (Hangfire.JobExpiration) or never existed. Read-only.")]
    public async Task<string> GetHangfireJob([Required, Description("Hangfire job id")] string jobId, CancellationToken cancellationToken = default)
    {
        JobDetailsDto? details;
        try
        {
            details = jobStorage.GetMonitoringApi().JobDetails(jobId);
        }
        catch (Exception exception)
        {
            return DevMcpJson.Serialize(new { Found = false, jobId, Error = exception.Message });
        }

        if (details is null)
            return DevMcpJson.Serialize(new { Found = false, jobId });

        await AuditJobsRead(jobId, HangfireText.NameOf(details.Job, details.InvocationData), cancellationToken);

        string? method = null;
        IEnumerable<string>? arguments = null;
        try
        {
            if (details.Job is not null)
            {
                method = $"{details.Job.Type.FullName}.{details.Job.Method.Name}";
                arguments = details.Job.Args.Select(HangfireText.FormatArgument).ToArray();
            }
        }
        catch (Exception exception)
        {
            method ??= exception.Message;
        }

        return DevMcpJson.Serialize(new
        {
            Found = true,
            jobId,
            CreatedAt = HangfireText.Utc(details.CreatedAt),
            ExpireAt = HangfireText.Utc(details.ExpireAt),
            Method = method,
            Arguments = arguments,
            LoadException = details.LoadException?.InnerException?.ToString() ?? details.LoadException?.ToString(),
            History = (details.History ?? []).Select(entry => new
            {
                entry.StateName,
                CreatedAt = HangfireText.Utc(entry.CreatedAt),
                entry.Reason,
                entry.Data
            })
        });
    }

    [McpServerTool(Name = nameof(ListHangfireRecurringJobs), Title = "List the recurring jobs", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Lists Hangfire recurring jobs with cron, last and next execution, last job id and last error. Read through JobStorage.GetConnection().GetRecurringJobs, not the jobs tables. Does not add, update or trigger recurring jobs.")]
    public string ListHangfireRecurringJobs()
    {
        using var connection = jobStorage.GetConnection();
        var recurring = connection.GetRecurringJobs();

        return DevMcpJson.Serialize(recurring.Select(job => new
        {
            job.Id,
            job.Cron,
            job.TimeZoneId,
            job.Queue,
            Method = job.Job is null ? null : $"{job.Job.Type.FullName}.{job.Job.Method.Name}",
            job.LastJobId,
            job.LastJobState,
            job.LastExecution,
            job.NextExecution,
            job.Error,
            job.CreatedAt,
            job.RetryAttempt
        }));
    }

    /// <summary>
    /// The activity log's row about jobs whose arguments were read, as BackgroundJobsController writes it, saved before the
    /// answer goes out: they carry what a job sends, such as a sign-in code in an email's body. Jobs belong to no tenant.
    /// </summary>
    private async Task AuditJobsRead(string? id, string? name, CancellationToken cancellationToken, IEnumerable<AuditChangeDto>? changes = null)
    {
        var row = db.Audit(AuditAction.Viewed, AuditItemType.BackgroundJob, id, name, changes: changes);
        //#if (multitenant == true)
        row.TenantId = null;
        //#endif

        await db.SaveChangesAsync(cancellationToken);
    }
}
