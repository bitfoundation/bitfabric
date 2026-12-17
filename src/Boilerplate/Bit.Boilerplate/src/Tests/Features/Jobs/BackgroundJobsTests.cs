using Boilerplate.Server.Api.Features.Identity;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Shared.Features.BackgroundJobs;
using Hangfire;

namespace Boilerplate.Tests.Features.Jobs;

/// <summary>
/// The Background jobs page's api (specs/background-jobs.md) as a global admin uses it, on the test server's own
/// Hangfire: the counts, a state's list in either order of time, a job's details with its arguments, and Delete and a
/// recurring job run now.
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

        await jobs.Delete([later], cancellationToken);
        var deleted = await jobs.GetJobs(BackgroundJobState.Deleted, 0, 20, null, cancellationToken);
        Assert.Contains(later, deleted.Items!.Select(job => job.Id).ToArray());
        Assert.AreEqual(1, (await jobs.GetOverview(cancellationToken)).Scheduled);

        var recurring = await jobs.GetRecurringJobs(cancellationToken);
        var sessions = recurring.Single(job => job.Id == UserSessionsRetentionJobRunner.RecurringJobId);
        Assert.AreEqual("UserSessionsRetentionJobRunner.EnforceRetention", sessions.Name);
        Assert.AreEqual(Cron.Daily(), sessions.Cron);

        await jobs.RunRecurringJob(UserSessionsRetentionJobRunner.RecurringJobId, cancellationToken);
        var run = await server.WaitForBackgroundJob<UserSessionsRetentionJobRunner>(null, cancellationToken);
        await server.WaitForBackgroundJobToSucceed(run.Id, cancellationToken);

        Assert.IsNull(await jobs.GetJob("no-such-job", cancellationToken));
        Assert.HasCount(24, (await jobs.GetHistory(BackgroundJobsPeriod.Day, cancellationToken)).Starts);
        Assert.HasCount(7, (await jobs.GetHistory(BackgroundJobsPeriod.Week, cancellationToken)).Starts);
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
        Assert.DoesNotContain(AppFeatures.System.Jobs_Manage, AppFeatures.GetTenantAdminFeatures().Select(feature => feature.Value).ToArray());

        // Hangfire's own dashboard is gone: the page is the one way in.
        using var http = server.CreateRawHttpClient();
        using var dashboard = await http.GetAsync("hangfire", cancellationToken);
        Assert.AreEqual(HttpStatusCode.NotFound, dashboard.StatusCode);
    }
}
