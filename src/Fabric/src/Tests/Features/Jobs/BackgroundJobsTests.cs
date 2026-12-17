using System.Collections.Concurrent;
using Bit.Fabric.Server.Api.Features.Audit;
using Bit.Fabric.Server.Api.Features.Identity;
using Bit.Fabric.Server.Api.Infrastructure.Services;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.BackgroundJobs;
using Hangfire;
using Hangfire.States;

namespace Bit.Fabric.Tests.Features.Jobs;

/// <summary>
/// The Background jobs page's api (bit Boilerplate's specs/background-jobs.md) as a global admin uses it, on the test
/// server's own Hangfire: the counts, a state's list in either order of time, a job's details with its arguments, Retry,
/// Delete and a recurring job run now, each in the activity log.
/// </summary>
[TestClass]
public class BackgroundJobsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheBackgroundJobs_Should_BeListedReadAndManaged_ByTheGlobalAdmin()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var admin = await SignInAsGlobalAdmin(server);
        var jobs = admin.GetController<IBackgroundJobsController>();

        var client = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>();
        var soon = client.Schedule<EmailServiceJobsRunner>(runner => runner.SendEmailJob("maya@example.com", "Maya", "Your sign-in code", "Your code is 482910", null!, default), TimeSpan.FromDays(1));
        var later = client.Schedule<EmailServiceJobsRunner>(runner => runner.SendEmailJob("daniel@example.com", "Daniel", "Your sign-in code", "Your code is 113355", null!, default), TimeSpan.FromDays(2));

        var overview = await jobs.GetOverview(TestContext.CancellationToken);
        Assert.AreEqual(2, overview.Scheduled);
        Assert.IsGreaterThan(0, overview.Recurring, "The app's recurring jobs.");
        Assert.IsNotEmpty(overview.Servers, "The test server runs jobs.");

        // Time is the one order the storage pages by, either way.
        var earliestFirst = await jobs.GetJobs(BackgroundJobState.Scheduled, 0, 20, ascending: true, TestContext.CancellationToken);
        var latestFirst = await jobs.GetJobs(BackgroundJobState.Scheduled, 0, 20, ascending: false, TestContext.CancellationToken);
        Assert.AreEqual(2, earliestFirst.TotalCount);
        Assert.AreSequenceEqual(new[] { soon, later }, earliestFirst.Items!.Select(job => job.Id).ToArray());
        Assert.AreSequenceEqual(new[] { later, soon }, latestFirst.Items!.Select(job => job.Id).ToArray());
        Assert.AreEqual("EmailServiceJobsRunner.SendEmailJob", earliestFirst.Items![0].Name);

        // The second page of one, from the far end.
        var secondOfLatestFirst = await jobs.GetJobs(BackgroundJobState.Scheduled, 1, 1, ascending: false, TestContext.CancellationToken);
        Assert.AreEqual(soon, secondOfLatestFirst.Items!.Single().Id);

        var details = await jobs.GetJob(soon, TestContext.CancellationToken);
        Assert.IsNotNull(details);
        Assert.AreEqual(BackgroundJobState.Scheduled, details.State);
        Assert.Contains("Your code is 482910", details.Arguments);
        Assert.AreEqual("Scheduled", details.History[0].State);

        var read = await AuditRow(server, AuditAction.Viewed, soon);
        Assert.AreEqual("EmailServiceJobsRunner.SendEmailJob", read.ItemTitle);
        Assert.IsNull(read.TenantId, "Jobs belong to no team: the row is in the whole app's log.");

        await jobs.Delete([later], TestContext.CancellationToken);
        var deleted = await jobs.GetJobs(BackgroundJobState.Deleted, 0, 20, null, TestContext.CancellationToken);
        Assert.Contains(later, deleted.Items!.Select(job => job.Id).ToArray());
        Assert.AreEqual(1, (await jobs.GetOverview(TestContext.CancellationToken)).Scheduled);
        await AuditRow(server, AuditAction.Deleted, later);

        var recurring = await jobs.GetRecurringJobs(TestContext.CancellationToken);
        var sessions = recurring.Single(job => job.Id == UserSessionsRetentionJobRunner.RecurringJobId);
        Assert.AreEqual("UserSessionsRetentionJobRunner.EnforceRetention", sessions.Name);
        Assert.AreEqual(Cron.Daily(), sessions.Cron);

        await jobs.RunRecurringJob(UserSessionsRetentionJobRunner.RecurringJobId, TestContext.CancellationToken);
        var run = await server.WaitForBackgroundJob<UserSessionsRetentionJobRunner>(null, TestContext.CancellationToken);
        await server.WaitForBackgroundJobToSucceed(run.Id, TestContext.CancellationToken);
        Assert.AreEqual("UserSessionsRetentionJobRunner.EnforceRetention", (await AuditRow(server, AuditAction.Created, run.Id)).ItemTitle);

        Assert.IsNull(await jobs.GetJob("no-such-job", TestContext.CancellationToken));
        Assert.HasCount(24, (await jobs.GetHistory(BackgroundJobsPeriod.Day, TestContext.CancellationToken)).Starts);
        Assert.HasCount(7, (await jobs.GetHistory(BackgroundJobsPeriod.Week, TestContext.CancellationToken)).Starts);
    }

    /// <summary>A failed job put back in its queue runs again; a running one is left to finish.</summary>
    [TestMethod]
    public async Task AFailedJob_Should_RunAgain_OnceRetried()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);
        await using var admin = await SignInAsGlobalAdmin(server);
        var jobs = admin.GetController<IBackgroundJobsController>();

        var key = Guid.NewGuid().ToString();
        var failed = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>().Enqueue<FailsOnce>(job => job.Run(key));
        await WaitForState(server, failed, FailedState.StateName);
        Assert.Contains(failed, (await jobs.GetJobs(BackgroundJobState.Failed, 0, 20, null, TestContext.CancellationToken)).Items!.Select(job => job.Id).ToArray());

        await jobs.Retry([failed], TestContext.CancellationToken);
        await WaitForState(server, failed, SucceededState.StateName);

        var retried = await AuditRow(server, AuditAction.Updated, failed);
        Assert.AreEqual("FailsOnce.Run", retried.ItemTitle);
        var change = retried.Changes.Single();
        Assert.AreEqual(("JobState", FailedState.StateName, EnqueuedState.StateName), (change.Field, change.Before, change.After));

        var running = server.ApiApp.Services.GetRequiredService<IBackgroundJobClient>().Enqueue<RunsUntilReleased>(job => job.Run(key));
        await WaitForState(server, running, ProcessingState.StateName);
        await jobs.Retry([running], TestContext.CancellationToken);
        await jobs.Delete([running], TestContext.CancellationToken);
        Assert.AreEqual(ProcessingState.StateName, (await jobs.GetJob(running, TestContext.CancellationToken))!.History[0].State);
        RunsUntilReleased.Release(key);
        await WaitForState(server, running, SucceededState.StateName);
    }

    /// <summary>A job's arguments carry what it sends, a sign-in code among them: only the global admin reads or runs them.</summary>
    [TestMethod]
    public async Task TheBackgroundJobs_Should_BeTheGlobalAdminsOnly()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        await using var anonymous = server.CreateAppClient();
        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => anonymous.GetController<IBackgroundJobsController>().GetOverview(TestContext.CancellationToken));

        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);
        await using var member = server.CreateAppClient();
        await member.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);
        var jobs = member.GetController<IBackgroundJobsController>();

        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.GetOverview(TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.GetJobs(BackgroundJobState.Failed, 0, 20, null, TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.GetJob("1", TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.Retry(["1"], TestContext.CancellationToken));
        await Assert.ThrowsExactlyAsync<ForbiddenException>(() => jobs.RunRecurringJob(UserSessionsRetentionJobRunner.RecurringJobId, TestContext.CancellationToken));

        Assert.Contains(AppFeatures.System.Jobs_Manage, AppFeatures.GetGlobalAdminFeatures().Select(feature => feature.Value).ToArray());
        Assert.DoesNotContain(AppFeatures.System.Jobs_Manage, AppFeatures.GetTenantAdminFeatures().Select(feature => feature.Value).ToArray());

        // Hangfire's own dashboard is gone: the page is the one way in.
        using var http = server.CreateRawHttpClient();
        using var dashboard = await http.GetAsync("hangfire", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NotFound, dashboard.StatusCode);
    }

    /// <summary>The one row of the activity log about the job that the action wrote.</summary>
    private async Task<AuditEntry> AuditRow(AppTestServer server, AuditAction action, string jobId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().AuditEntries.IgnoreQueryFilters()
            .SingleAsync(entry => entry.ItemType == AuditItemType.BackgroundJob && entry.Action == action && entry.ItemId == jobId, TestContext.CancellationToken);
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

    /// <summary>An account of its own in the seeded g-admin role, signed in after it joined, so its token carries the role.</summary>
    private async Task<AppClient> SignInAsGlobalAdmin(AppTestServer server)
    {
        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var userId = await dbContext.Users.Where(user => user.Email == email).Select(user => user.Id).SingleAsync(TestContext.CancellationToken);
            var roleId = await dbContext.Roles.Where(role => role.Name == AppRoles.GlobalAdmin).Select(role => role.Id).SingleAsync(TestContext.CancellationToken);

            await dbContext.UserRoles.AddAsync(new UserRole { UserId = userId, RoleId = roleId }, TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);

        return client;
    }
}
