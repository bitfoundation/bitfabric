//+:cnd:noEmit
using System.Collections.Concurrent;
using Boilerplate.Server.Api.Features.Audit;
using Boilerplate.Server.Api.Features.Identity;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.BackgroundJobs;
using Hangfire;
using Hangfire.States;

namespace Boilerplate.Tests.Features.Jobs;

/// <summary>
/// The Background jobs page's api (specs/background-jobs.md) as a global admin uses it, on the test server's own
/// Hangfire: the counts, a state's list in either order of time, a job's details with its arguments, Retry, Delete and a
/// recurring job run now, each in the activity log.
/// </summary>
[TestClass]
public class BackgroundJobsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheGlobalAdminListsReadsAndManagesTheBackgroundJobs()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var admin = server.CreateAppClient();
        var (_, adminId) = await TestAccountUtils.CreateAndSignIn(admin, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(admin, adminId, cancellationToken);
        var jobs = admin.GetController<IBackgroundJobsController>();

        var client = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>();
        var soon = client.Schedule<EmailServiceJobsRunner>(runner => runner.SendEmailJob("maya@example.com", "Maya", "Your sign-in code", "Your code is 482910", null!, default), TimeSpan.FromDays(1));
        var later = client.Schedule<EmailServiceJobsRunner>(runner => runner.SendEmailJob("daniel@example.com", "Daniel", "Your sign-in code", "Your code is 113355", null!, default), TimeSpan.FromDays(2));

        var overview = await jobs.GetOverview(cancellationToken);
        Assert.AreEqual(2, overview.Scheduled);
        Assert.IsGreaterThan(0, overview.Recurring, "The app's recurring jobs.");
        Assert.IsNotEmpty(overview.Servers, "The test server runs jobs.");

        // Time is the one order the storage pages by, either way.
        var earliestFirst = await jobs.GetJobs(BackgroundJobState.Scheduled, 0, 20, ascending: true, cancellationToken);
        var latestFirst = await jobs.GetJobs(BackgroundJobState.Scheduled, 0, 20, ascending: false, cancellationToken);
        Assert.AreEqual(2, earliestFirst.TotalCount);
        Assert.AreSequenceEqual(new[] { soon, later }, earliestFirst.Items!.Select(job => job.Id).ToArray());
        Assert.AreSequenceEqual(new[] { later, soon }, latestFirst.Items!.Select(job => job.Id).ToArray());
        Assert.AreEqual("EmailServiceJobsRunner.SendEmailJob", earliestFirst.Items![0].Name);

        // The second page of one, from the far end.
        var secondOfLatestFirst = await jobs.GetJobs(BackgroundJobState.Scheduled, 1, 1, ascending: false, cancellationToken);
        Assert.AreEqual(soon, secondOfLatestFirst.Items!.Single().Id);

        var details = await jobs.GetJob(soon, cancellationToken);
        Assert.IsNotNull(details);
        Assert.AreEqual(BackgroundJobState.Scheduled, details.State);
        Assert.Contains("Your code is 482910", details.Arguments);
        Assert.AreEqual("Scheduled", details.History[0].State);

        var read = await AuditRow(server, adminId, AuditAction.Viewed, soon);
        Assert.AreEqual("EmailServiceJobsRunner.SendEmailJob", read.ItemTitle);
        //#if (multitenant == true)
        Assert.IsNull(read.TenantId, "Jobs belong to no tenant: the row is in the whole app's log.");
        //#endif

        await jobs.Delete([later], cancellationToken);
        var deleted = await jobs.GetJobs(BackgroundJobState.Deleted, 0, 20, null, cancellationToken);
        Assert.Contains(later, deleted.Items!.Select(job => job.Id).ToArray());
        Assert.AreEqual(1, (await jobs.GetOverview(cancellationToken)).Scheduled);
        await AuditRow(server, adminId, AuditAction.Deleted, later);

        var recurring = await jobs.GetRecurringJobs(cancellationToken);
        var sessions = recurring.Single(job => job.Id == UserSessionsRetentionJobRunner.RecurringJobId);
        Assert.AreEqual("UserSessionsRetentionJobRunner.EnforceRetention", sessions.Name);
        Assert.AreEqual(Cron.Daily(), sessions.Cron);

        await jobs.RunRecurringJob(UserSessionsRetentionJobRunner.RecurringJobId, cancellationToken);
        var run = await server.WaitForBackgroundJob<UserSessionsRetentionJobRunner>(null, cancellationToken);
        await server.WaitForBackgroundJobToSucceed(run.Id, cancellationToken);
        Assert.AreEqual("UserSessionsRetentionJobRunner.EnforceRetention", (await AuditRow(server, adminId, AuditAction.Created, run.Id)).ItemTitle);

        Assert.IsNull(await jobs.GetJob("no-such-job", cancellationToken));
        Assert.HasCount(24, (await jobs.GetHistory(BackgroundJobsPeriod.Day, cancellationToken)).Starts);
        Assert.HasCount(7, (await jobs.GetHistory(BackgroundJobsPeriod.Week, cancellationToken)).Starts);
    }

    /// <summary>A failed job put back in its queue runs again; a running one is left to finish.</summary>
    [TestMethod]
    public async Task AFailedJobRunsAgainOnceRetried()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var admin = server.CreateAppClient();
        var (_, adminId) = await TestAccountUtils.CreateAndSignIn(admin, cancellationToken);
        await using var globalAdminGrant = await TestAccountUtils.MakeGlobalAdmin(admin, adminId, cancellationToken);
        var jobs = admin.GetController<IBackgroundJobsController>();

        var key = Guid.NewGuid().ToString();
        var failed = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>().Enqueue<FailsOnce>(job => job.Run(key));
        await WaitForState(server, failed, FailedState.StateName);
        Assert.Contains(failed, (await jobs.GetJobs(BackgroundJobState.Failed, 0, 20, null, cancellationToken)).Items!.Select(job => job.Id).ToArray());

        await jobs.Retry([failed], cancellationToken);
        await WaitForState(server, failed, SucceededState.StateName);

        var retried = await AuditRow(server, adminId, AuditAction.Updated, failed);
        Assert.AreEqual("FailsOnce.Run", retried.ItemTitle);
        var change = retried.Changes.Single();
        Assert.AreEqual(("JobState", FailedState.StateName, EnqueuedState.StateName), (change.Field, change.Before, change.After));

        var running = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>().Enqueue<RunsUntilReleased>(job => job.Run(key));
        await WaitForState(server, running, ProcessingState.StateName);
        await jobs.Retry([running], cancellationToken);
        await jobs.Delete([running], cancellationToken);
        Assert.AreEqual(ProcessingState.StateName, (await jobs.GetJob(running, cancellationToken))!.History[0].State);
        RunsUntilReleased.Release(key);
        await WaitForState(server, running, SucceededState.StateName);
    }

    /// <summary>A job's arguments carry what it sends, a sign-in code among them: only the global admin reads or runs them.</summary>
    [TestMethod]
    public async Task OnlyTheGlobalAdminReachesTheBackgroundJobs()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var anonymous = server.CreateAppClient();
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => anonymous.GetController<IBackgroundJobsController>().GetOverview(cancellationToken));

        await using var member = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(member, cancellationToken);
        var jobs = member.GetController<IBackgroundJobsController>();

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.GetOverview(cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.GetJobs(BackgroundJobState.Failed, 0, 20, null, cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.GetJob("1", cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.Retry(["1"], cancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.RunRecurringJob(UserSessionsRetentionJobRunner.RecurringJobId, cancellationToken));

        Assert.Contains(AppFeatures.System.Jobs_Manage, AppFeatures.GetGlobalAdminFeatures().Select(feature => feature.Value).ToArray());
        //#if (multitenant == true)
        Assert.DoesNotContain(AppFeatures.System.Jobs_Manage, AppFeatures.GetTenantAdminFeatures().Select(feature => feature.Value).ToArray());
        //#endif

        // Hangfire's own dashboard is gone: the page is the one way in.
        using var http = server.CreateRawHttpClient();
        using var dashboard = await http.GetAsync("hangfire", cancellationToken);
        Assert.AreEqual(HttpStatusCode.NotFound, dashboard.StatusCode);
    }

    /// <summary>
    /// The one row the test's admin wrote in the activity log about the job: every test server's Hangfire numbers its jobs
    /// from 1 again, while the database keeps the rows of earlier runs.
    /// </summary>
    private async Task<AuditEntry> AuditRow(AppTestServer server, Guid adminId, AuditAction action, string jobId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.IgnoreQueryFilters()
            .SingleAsync(entry => entry.ItemType == AuditItemType.BackgroundJob && entry.Action == action && entry.ItemId == jobId && entry.UserId == adminId, TestContext.CancellationToken);
    }

    private async Task WaitForState(AppTestServer server, string jobId, string state)
    {
        using var connection = server.ApiApp.Services.GetRequiredService<JobStorage>().GetConnection();
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (connection.GetJobData(jobId)?.State != state)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail($"Background job {jobId} is {connection.GetJobData(jobId)?.State}, not {state}, after 30 seconds.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }
    }

    /// <summary>Runs until the test releases it, so the test can act on a job while it runs.</summary>
    public class RunsUntilReleased
    {
        private static readonly ConcurrentDictionary<string, TaskCompletionSource> gates = new();

        public static void Release(string key) => gates.GetOrAdd(key, _ => new(TaskCreationOptions.RunContinuationsAsynchronously)).TrySetResult();

        public async Task Run(string key) => await gates.GetOrAdd(key, _ => new(TaskCreationOptions.RunContinuationsAsynchronously)).Task.WaitAsync(TimeSpan.FromMinutes(1));
    }

    /// <summary>Fails its first run and succeeds the next, with none of Hangfire's own retries in between.</summary>
    public class FailsOnce
    {
        private static readonly ConcurrentDictionary<string, int> runs = new();

        [AutomaticRetry(Attempts = 0)]
        public void Run(string key)
        {
            if (runs.AddOrUpdate(key, 1, (_, count) => count + 1) is 1)
                throw new InvalidOperationException("The first run fails.");
        }
    }
}
