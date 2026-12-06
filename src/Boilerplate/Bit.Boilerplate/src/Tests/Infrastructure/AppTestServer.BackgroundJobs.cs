using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.Storage;

namespace Boilerplate.Tests.Infrastructure;

/// <summary>A background job in this server's in-process Hangfire storage: its id, its current state and what it runs.</summary>
public sealed record TestBackgroundJob(string Id, string State, Job Job);

/// <summary>
/// Reads and drives this server's Hangfire, the in-memory storage every test server gets (See AddTestApiProjectServices),
/// by what a job is about rather than by waiting for its side effects.
/// </summary>
public partial class AppTestServer
{
    private const int AllJobs = 10_000;

    /// <summary>
    /// The jobs that call a method of <typeparamref name="TJobRunner"/> and satisfy <paramref name="predicate"/>, which reads
    /// the method and its arguments (<see cref="Job.Method"/>, <see cref="Job.Args"/>), in every state, newest first.
    /// </summary>
    public IReadOnlyList<TestBackgroundJob> FindBackgroundJobs<TJobRunner>(Func<Job, bool>? predicate = null)
    {
        var monitoringApi = ApiApp.Services.GetRequiredService<JobStorage>().GetMonitoringApi();

        IEnumerable<(string Id, string State, Job? Job)> jobs =
        [
            .. monitoringApi.Queues().SelectMany(queue => monitoringApi.EnqueuedJobs(queue.Name, 0, AllJobs)).Select(job => (job.Key, EnqueuedState.StateName, job.Value.Job)),
            .. monitoringApi.ScheduledJobs(0, AllJobs).Select(job => (job.Key, ScheduledState.StateName, job.Value.Job)),
            .. monitoringApi.ProcessingJobs(0, AllJobs).Select(job => (job.Key, ProcessingState.StateName, job.Value.Job)),
            .. monitoringApi.SucceededJobs(0, AllJobs).Select(job => (job.Key, SucceededState.StateName, job.Value.Job)),
            .. monitoringApi.FailedJobs(0, AllJobs).Select(job => (job.Key, FailedState.StateName, job.Value.Job)),
            .. monitoringApi.DeletedJobs(0, AllJobs).Select(job => (job.Key, DeletedState.StateName, job.Value.Job)),
        ];

        return [.. jobs
            .Where(job => job.Job?.Type == typeof(TJobRunner) && (predicate is null || predicate(job.Job)))
            .DistinctBy(job => job.Id)
            .Select(job => new TestBackgroundJob(job.Id, job.State, job.Job!))
            .OrderByDescending(job => monitoringApi.JobDetails(job.Id)?.CreatedAt)];
    }

    /// <summary>
    /// Waits for the newest job <see cref="FindBackgroundJobs"/> finds, in whatever state it is, or throws after a timeout.
    /// </summary>
    public async Task<TestBackgroundJob> WaitForBackgroundJob<TJobRunner>(Func<Job, bool>? predicate, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            if (FindBackgroundJobs<TJobRunner>(predicate) is [var job, ..])
                return job;

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"No background job of {typeof(TJobRunner).Name} matched within 30 seconds.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }

    /// <summary>The recurring jobs this server's Hangfire has, as the app scheduled them on start.</summary>
    public IReadOnlyList<RecurringJobDto> GetRecurringJobs()
    {
        using var connection = ApiApp.Services.GetRequiredService<JobStorage>().GetConnection();

        return connection.GetRecurringJobs();
    }

    /// <summary>
    /// Runs the recurring job <paramref name="recurringJobId"/> now, rather than at its next occurrence, and waits until it
    /// succeeds; throws with the job's exception if it fails, or after a timeout. Returns the id of the run.
    /// </summary>
    public async Task<string> RunRecurringJobNow(string recurringJobId, CancellationToken cancellationToken)
    {
        var recurringJobManager = (IRecurringJobManagerV2)ApiApp.Services.GetRequiredService<IRecurringJobManager>();

        var jobId = recurringJobManager.TriggerJob(recurringJobId)
            ?? throw new InvalidOperationException($"There is no recurring job '{recurringJobId}' to run (See {nameof(GetRecurringJobs)}).");

        await WaitForBackgroundJobToSucceed(jobId, cancellationToken);

        return jobId;
    }

    /// <summary>Waits until the job <paramref name="jobId"/> succeeds; throws with its exception if it fails, or after a timeout.</summary>
    public async Task WaitForBackgroundJobToSucceed(string jobId, CancellationToken cancellationToken)
    {
        var monitoringApi = ApiApp.Services.GetRequiredService<JobStorage>().GetMonitoringApi();

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            var history = monitoringApi.JobDetails(jobId)?.History ?? [];
            var state = history.FirstOrDefault();

            if (state?.StateName == SucceededState.StateName)
                return;

            // Newest first; a failed run that Hangfire is about to retry is already Scheduled again.
            if (history.FirstOrDefault(entry => entry.StateName == FailedState.StateName) is { } failed)
            {
                failed.Data.TryGetValue("ExceptionType", out var exceptionType);
                failed.Data.TryGetValue("ExceptionMessage", out var exceptionMessage);
                throw new InvalidOperationException($"Background job {jobId} failed: {exceptionType}: {exceptionMessage}");
            }

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"Background job {jobId} did not succeed within 30 seconds; it is {state?.StateName ?? "nowhere to be found"}.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }
}
