//+:cnd:noEmit
using Boilerplate.Shared.Features.BackgroundJobs;
using Boilerplate.Shared.Features.BackgroundJobs.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;

/// <summary>
/// The Background jobs page's sample world: the app's own jobs over the last week - the codes and sign-in alerts emailed,
/// texted and pushed as people sign in, the cache purges, and the recurring jobs Program.Middlewares.ScheduleAppRecurringJobs
/// schedules - on two servers. Each failure ends where its job's [AutomaticRetry] leaves it: an email or a text that runs out
/// of retries is deleted, not failed. The times count back from now, so "2 min ago" stays true, and what ran in a given minute
/// is the same on every run. The Failures and Servers switches pick how bad things are.
/// </summary>
public sealed class BackgroundJobsSamples
{
    public const string FailuresSwitch = "failures";
    public const string NoFailures = "none";
    public const string SomeFailures = "some";
    public const string ManyFailures = "many";

    public const string ServersSwitch = "servers";
    public const string ServersRunning = "running";
    public const string ServersStopped = "stopped";

    /// <summary>The newest failed job's id, which the Job details switch opens.</summary>
    public const string NewestFailedId = "18392";

    private const string Queue = "default";
    private const int NewestSucceededId = 18_300;
    private const int NewestId = 18_410;
    private const int LatencyMs = 35;
    private const string FailedReason = "An exception occurred during performance of the job.";
    private const string AppHost = "app.example.com";

    private enum Topic { SignInCode, NewSignIn, ConfirmEmail, TwoFactor, ResetPassword }

    /// <summary>A job's method, its arguments as HangfireText.FormatArgument writes them, and its [AutomaticRetry]: Hangfire's default is 10 attempts, left failed when they run out.</summary>
    private sealed record Kind(string Type, string Folder, string Method, int TookMs, Func<Topic, int, DateTimeOffset, string[]> Args,
        int Attempts = 10, int[]? Delays = null, bool DeleteWhenExceeded = false, (string Type, string Message)? Failure = null);

    private sealed class Job
    {
        public required string Id { get; init; }
        public required Kind Kind { get; init; }
        public Topic Topic { get; init; }
        public required int Seed { get; init; }
        public BackgroundJobState State { get; set; }
        public DateTimeOffset At { get; set; }
        public DateTimeOffset CreatedAt { get; init; }
        /// <summary>How many of its runs failed, each but the last followed by a retry.</summary>
        public int FailedRuns { get; init; }
        /// <summary>Why it reached its state, such as a retry's attempt.</summary>
        public string? Reason { get; set; }
        /// <summary>Its history before Retry or Delete changed its state, newest first.</summary>
        public List<BackgroundJobStateChangeDto> Earlier { get; set; } = [];
    }

    private static readonly string[] Servers = ["api-7f9c4b6d8-x2kqp:1:3a6e1c2b", "api-7f9c4b6d8-m8wzt:1:9d40f7a5"];

    private static readonly string[] People = ["maya@example.com", "daniel@example.com", "saleh@example.com", "zahra@example.com", "lena@example.com", "omar@example.com"];
    private static readonly string[] Devices = ["Chrome on Windows", "Safari on iPhone", "Edge on Windows", "Firefox on macOS", "Chrome on Android"];
    private static readonly string[] Ips = ["203.0.113.24", "198.51.100.7", "192.0.2.61", "203.0.113.180"];

    private static readonly string[] RecurringArgs = ["<CancellationToken>"];

    private static readonly Kind Email = new("EmailServiceJobsRunner", "Infrastructure/Services", "SendEmailJob", 1_400, EmailArgs,
        Attempts: 3, Delays: [30], DeleteWhenExceeded: true,
        Failure: ("System.Net.Mail.SmtpException", "Service not available, closing transmission channel. The server response was: 4.7.0 Temporary system problem. Try again later"));

    private static readonly Kind Sms = new("PhoneServiceJobsRunner", "Infrastructure/Services", "SendSms", 900, SmsArgs,
        Attempts: 3, Delays: [30], DeleteWhenExceeded: true,
        Failure: ("System.Net.Http.HttpRequestException", "Response status code does not indicate success: 503 (Service Unavailable)."));

    //#if (notification == true)
    private static readonly Kind Push = new("PushNotificationJobRunner", "Features/PushNotification", "RequestPush", 520, PushArgs);
    //#endif

    private static readonly Kind PhoneCode = new("PhoneCodeChannelsService", "Infrastructure/Services", "SendInBackground", 760, PhoneCodeArgs,
        Attempts: 0,
        Failure: ("System.Security.Cryptography.CryptographicException", "The key {0b6c2f4e-8a1d-4f3b-9c7e-5d2a1b0e3f48} was not found in the key ring. For more information go to https://aka.ms/aspnet/dataprotectionwarning"));

    //#if (cloudflare == true)
    private static readonly Kind CachePurge = new("ResponseCacheService", "Infrastructure/Services", "PurgeCloudflareCache", 380, CachePurgeArgs,
        Attempts: 34, Delays: [15, 60, 180, 600, 1800, 21600],
        Failure: ("System.InvalidOperationException", """Cloudflare cache purge of zone '023e105f4ecef8ad9ca31a8372d0c353' failed with 403: {"success":false,"errors":[{"code":10000,"message":"Authentication error"}],"messages":[],"result":null}"""));
    //#endif

    private static readonly Kind PurgeAll = new("ResponseCacheService", "Infrastructure/Services", "PurgeAllResponses", 60, (_, _, _) => []);

    /// <summary>The jobs left failed once their retries run out; the first is what a bad hour fails.</summary>
    private static readonly Kind[] FailingKinds =
    [
        //#if (cloudflare == true)
        CachePurge,
        //#endif
        PhoneCode
    ];

    /// <summary>Program.Middlewares.ScheduleAppRecurringJobs's jobs: their ids, runners and crons.</summary>
    private static readonly (string Id, Kind Kind, string Cron)[] RecurringKinds =
    [
        ("UserSessionsRetentionJobRunner", new("UserSessionsRetentionJobRunner", "Features/Identity", "EnforceRetention", 310, (_, _, _) => RecurringArgs), "0 0 * * *"),
        ("AuditEntriesRetentionJobRunner", new("AuditEntriesRetentionJobRunner", "Features/Audit", "EnforceRetention", 520, (_, _, _) => RecurringArgs), "0 0 * * *"),
        ("UnconfirmedUsersRetentionJobRunner", new("UnconfirmedUsersRetentionJobRunner", "Features/Identity", "EnforceRetention", 180, (_, _, _) => RecurringArgs), "0 0 * * *"),
        ("OAuthRetentionJobRunner", new("OAuthRetentionJobRunner", "Features/Identity/OAuth", "EnforceRetention", 120, (_, _, _) => RecurringArgs), "0 0 * * *"),
        //#if (multitenant == true)
        ("TenantDomainsCheckJobRunner", new("TenantDomainsCheckJobRunner", "Features/Tenants", "CheckDomains", 640, (_, _, _) => RecurringArgs), "0 0 * * *"),
        //#endif
        //#if (notification == true)
        ("PushSubscriptionsRetentionJobRunner", new("PushSubscriptionsRetentionJobRunner", "Features/PushNotification", "EnforceRetention", 90, (_, _, _) => RecurringArgs), "0 0 * * *"),
        //#endif
        //#if (signalR == true || module == "Admin" || module == "Sales")
        ("AttachmentsRetentionJobRunner", new("AttachmentsRetentionJobRunner", "Features/Attachments", "EnforceRetention", 95, (_, _, _) => RecurringArgs), "0 * * * *"),
        //#endif
        //#if (offlineDb == true)
        ("OfflineSyncRetentionJobRunner", new("OfflineSyncRetentionJobRunner", "Features/OfflineSync", "EnforceRetention", 240, (_, _, _) => RecurringArgs), "0 0 * * *"),
        //#endif
        //#if (module == "Sales" || module == "Admin")
        ("CachePurgeJobRunner", new("CachePurgeJobRunner", "Features/Products", "PurgePending", 60, (_, _, _) => RecurringArgs), "*/5 * * * *"),
        //#endif
    ];

    /// <summary>What people do, one in so many minutes at the busiest hour.</summary>
    private static readonly (Topic Topic, int OneIn)[] Events = [(Topic.SignInCode, 10), (Topic.NewSignIn, 20), (Topic.ConfirmEmail, 40), (Topic.TwoFactor, 45), (Topic.ResetPassword, 60)];

    /// <summary>How busy each hour of the day (UTC) is, out of 9.</summary>
    private static readonly int[] Busy = [1, 1, 1, 1, 1, 1, 2, 4, 6, 8, 9, 9, 8, 8, 9, 9, 8, 7, 6, 5, 4, 3, 2, 1];

    private readonly DateTimeOffset now;
    private readonly DateTimeOffset hour;
    private readonly bool serversStopped;
    private readonly Dictionary<BackgroundJobState, List<Job>> jobs = Enum.GetValues<BackgroundJobState>().ToDictionary(state => state, _ => new List<Job>());
    private readonly List<RecurringJobDto> recurring;
    private readonly long[] hourlySucceeded = new long[24 * 7];
    private readonly long[] hourlyFailed = new long[24 * 7];
    private int nextId = NewestId + 1;

    public BackgroundJobsSamples(string? failures, string? servers)
    {
        now = DateTimeOffset.UtcNow;
        hour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        serversStopped = servers is ServersStopped;

        var failedCount = failures switch { NoFailures => 0, ManyFailures => 27, _ => 3 };

        BuildSucceeded();
        BuildFailed(failedCount);
        BuildWaiting(failedCount);
        BuildFailedHistory(failures);

        recurring = BuildRecurring();
    }

    private DateTimeOffset FirstHour => hour.AddHours(-(hourlySucceeded.Length - 1));

    private static string KindName(Kind kind) => $"{kind.Type}.{kind.Method}";

    private static bool IsRecurring(Kind kind) => RecurringKinds.Any(entry => entry.Kind == kind);

    /// <summary>The servers' queue and the servers themselves, which run whether or not a job ever did.</summary>
    private List<BackgroundJobQueueDto> Queues(long length) => [new() { Name = Queue, Length = length, Fetched = 0 }];

    private List<BackgroundJobServerDto> RunningServers => serversStopped ? [] :
    [
        new() { Name = Servers[0], Workers = 10, Queues = [Queue], StartedAt = now.AddDays(-3).AddHours(-4), Heartbeat = DateTimeOffset.UtcNow.AddSeconds(-6) },
        new() { Name = Servers[1], Workers = 10, Queues = [Queue], StartedAt = now.AddDays(-3).AddHours(-4).AddMinutes(1), Heartbeat = DateTimeOffset.UtcNow.AddSeconds(-11) }
    ];

    public BackgroundJobsOverviewDto Overview() => new()
    {
        Enqueued = jobs[BackgroundJobState.Enqueued].Count,
        Scheduled = jobs[BackgroundJobState.Scheduled].Count,
        Processing = jobs[BackgroundJobState.Processing].Count,
        Succeeded = jobs[BackgroundJobState.Succeeded].Count,
        Failed = jobs[BackgroundJobState.Failed].Count,
        Deleted = jobs[BackgroundJobState.Deleted].Count,
        Recurring = recurring.Count,
        Retries = jobs[BackgroundJobState.Scheduled].Count(job => job.Reason?.StartsWith("Retry", StringComparison.Ordinal) is true),
        Queues = Queues(jobs[BackgroundJobState.Enqueued].Count),
        Servers = RunningServers
    };

    /// <summary>An app no job ran in yet: its servers run and its recurring jobs are scheduled, as both start with the app.</summary>
    public BackgroundJobsOverviewDto EmptyOverview() => new() { Recurring = recurring.Count, Queues = Queues(0), Servers = RunningServers };

    public BackgroundJobsHistoryDto History(BackgroundJobsPeriod period)
    {
        if (period is BackgroundJobsPeriod.Day)
        {
            return new()
            {
                Starts = [.. Enumerable.Range(0, 24).Select(i => hour.AddHours(i - 23))],
                Succeeded = hourlySucceeded[^24..],
                Failed = hourlyFailed[^24..]
            };
        }

        var day0 = new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(-6);
        var succeeded = new long[7];
        var failed = new long[7];

        for (var i = 0; i < hourlySucceeded.Length; i++)
        {
            var dayIndex = (int)Math.Floor((FirstHour.AddHours(i) - day0).TotalDays);

            if (dayIndex < 0)
                continue;

            succeeded[dayIndex] += hourlySucceeded[i];
            failed[dayIndex] += hourlyFailed[i];
        }

        return new()
        {
            Starts = [.. Enumerable.Range(0, 7).Select(i => day0.AddDays(i))],
            Succeeded = succeeded,
            Failed = failed
        };
    }

    public static BackgroundJobsHistoryDto EmptyHistory(BackgroundJobsPeriod period)
    {
        var now = DateTimeOffset.UtcNow;
        var count = period is BackgroundJobsPeriod.Day ? 24 : 7;
        var start = period is BackgroundJobsPeriod.Day
            ? new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero).AddHours(-23)
            : new DateTimeOffset(now.Year, now.Month, now.Day, 0, 0, 0, TimeSpan.Zero).AddDays(-6);

        return new()
        {
            Starts = [.. Enumerable.Range(0, count).Select(i => period is BackgroundJobsPeriod.Day ? start.AddHours(i) : start.AddDays(i))],
            Succeeded = new long[count],
            Failed = new long[count]
        };
    }

    public PagedResponse<BackgroundJobDto> Page(BackgroundJobState state, int skip, int take, bool? ascending)
    {
        IEnumerable<Job> list = jobs[state];

        if (ascending is { } up)
        {
            list = up ? list.OrderBy(job => job.At) : list.OrderByDescending(job => job.At);
        }

        return new([.. list.Skip(skip).Take(take).Select(Row)], jobs[state].Count);
    }

    public BackgroundJobDetailsDto? Find(string id)
    {
        var job = jobs.Values.SelectMany(list => list).FirstOrDefault(job => job.Id == id);

        return job is null ? null : Details(job);
    }

    public List<RecurringJobDto> Recurring() => recurring;

    /// <summary>The recurring jobs of an app that just started: scheduled, and none has run.</summary>
    public List<RecurringJobDto> NewRecurring() => [.. recurring.Select(job => new RecurringJobDto { Id = job.Id, Name = job.Name, Cron = job.Cron, TimeZone = job.TimeZone, Queue = job.Queue, NextExecution = job.NextExecution })];

    /// <summary>Back to its queue, as Retry, Run now and Run again do.</summary>
    public void Requeue(string[] ids)
    {
        foreach (var job in Take(ids))
        {
            job.Earlier = History(job);
            job.State = BackgroundJobState.Enqueued;
            job.At = DateTimeOffset.UtcNow;
            job.Reason = null;
            jobs[BackgroundJobState.Enqueued].Insert(0, job);
        }
    }

    public void Delete(string[] ids)
    {
        foreach (var job in Take(ids))
        {
            job.Earlier = History(job);
            job.State = BackgroundJobState.Deleted;
            job.At = DateTimeOffset.UtcNow;
            job.Reason = null;
            jobs[BackgroundJobState.Deleted].Insert(0, job);
        }
    }

    public void Trigger(string recurringId)
    {
        var entry = recurring.FirstOrDefault(job => job.Id == recurringId);
        var kind = RecurringKinds.FirstOrDefault(pair => pair.Id == recurringId).Kind;

        if (entry is null || kind is null)
            return;

        var at = DateTimeOffset.UtcNow;
        var job = new Job { Id = NextId(), Kind = kind, Seed = nextId, State = BackgroundJobState.Enqueued, At = at, CreatedAt = at, Reason = "Triggered using recurring job manager" };
        jobs[BackgroundJobState.Enqueued].Insert(0, job);

        entry.LastExecution = job.At;
        entry.LastJobId = job.Id;
        entry.LastJobState = "Enqueued";
    }

    private List<Job> Take(string[] ids)
    {
        List<Job> taken = [];

        foreach (var list in jobs.Values)
        {
            taken.AddRange(list.Where(job => ids.Contains(job.Id)));
            list.RemoveAll(job => ids.Contains(job.Id));
        }

        return taken;
    }

    private string NextId() => (nextId++).ToString(CultureInfo.InvariantCulture);

    /// <summary>A week of what ran, counted by hour; its last day is the succeeded list, newest first.</summary>
    private void BuildSucceeded()
    {
        List<(DateTimeOffset At, Kind Kind, Topic Topic, int Seed)> lastDay = [];

        for (var minuteStart = FirstHour; minuteStart < now; minuteStart = minuteStart.AddMinutes(1))
        {
            foreach (var run in RunsIn(minuteStart))
            {
                if (run.At >= now)
                    continue;

                hourlySucceeded[(int)(run.At - FirstHour).TotalHours]++;

                if (run.At > now.AddDays(-1))
                {
                    lastDay.Add(run);
                }
            }
        }

        var id = NewestSucceededId;

        foreach (var run in lastDay.OrderByDescending(run => run.At))
        {
            jobs[BackgroundJobState.Succeeded].Add(new()
            {
                Id = (id--).ToString(CultureInfo.InvariantCulture),
                Kind = run.Kind,
                Topic = run.Topic,
                Seed = run.Seed,
                State = BackgroundJobState.Succeeded,
                At = run.At,
                CreatedAt = run.At.AddMilliseconds(-run.Kind.TookMs - LatencyMs)
            });
        }
    }

    /// <summary>The jobs that ran in one minute, each at the time it succeeded: the recurring ones on their schedule, and the ones people's actions start, busier by day.</summary>
    private static IEnumerable<(DateTimeOffset At, Kind Kind, Topic Topic, int Seed)> RunsIn(DateTimeOffset minuteStart)
    {
        var minute = minuteStart.ToUnixTimeSeconds() / 60;

        for (var i = 0; i < RecurringKinds.Length; i++)
        {
            var (_, kind, cron) = RecurringKinds[i];

            if (LastRunOf(cron, minuteStart) == minuteStart)
            {
                yield return (minuteStart.AddMilliseconds(i * 150 + LatencyMs + kind.TookMs), kind, Topic.SignInCode, (int)(minute % 997) + i);
            }
        }

        for (var e = 0; e < Events.Length; e++)
        {
            if (Happens(minute, e, Events[e].OneIn, minuteStart.Hour) is false)
                continue;

            var seed = SeedOf(minute, e);
            var at = minuteStart.AddSeconds(seed % 60);

            foreach (var (kind, afterMs) in Sends(Events[e].Topic, seed))
            {
                yield return (at.AddMilliseconds(afterMs + LatencyMs + kind.TookMs), kind, Events[e].Topic, seed);
            }
        }

        //#if (cloudflare == true)
        // A profile picture changed, so its cached copies are purged on the CDN too.
        if (Happens(minute, Events.Length, 75, minuteStart.Hour))
        {
            var seed = SeedOf(minute, Events.Length);
            yield return (minuteStart.AddSeconds(seed % 60).AddMilliseconds(LatencyMs + CachePurge.TookMs), CachePurge, Topic.SignInCode, seed);
        }
        //#endif
    }

    /// <summary>What one action sends, as IdentityController sends it: an email, a text when the phone number is confirmed, and a push.</summary>
    private static IEnumerable<(Kind Kind, int AfterMs)> Sends(Topic topic, int seed)
    {
        yield return (Email, 0);

        if (topic is not Topic.ConfirmEmail && seed % 3 is 0)
            yield return (Sms, 30);

        //#if (notification == true)
        if (topic is not Topic.ConfirmEmail)
            yield return (Push, 60);
        //#endif

        // The texted code, sent over Telegram or WhatsApp too when the person asks a few seconds later (PhoneCodeChannelsService.Send).
        if (topic is Topic.ResetPassword && seed % 6 is 0)
            yield return (PhoneCode, 8_000 + seed % 7_000);
    }

    /// <summary>A few failed jobs over the last two hours, and for a bad hour two to three hours ago, many more.</summary>
    private void BuildFailed(int count)
    {
        for (var i = 0; i < count; i++)
        {
            var kind = i < 3 ? FailingKinds[i % FailingKinds.Length] : FailingKinds[0];
            var at = i < 3 ? now.AddMinutes(-(4 + i * 47)) : now.AddMinutes(-(125 + i * 2));
            var id = (int.Parse(NewestFailedId, CultureInfo.InvariantCulture) - i * 3).ToString(CultureInfo.InvariantCulture);

            jobs[BackgroundJobState.Failed].Add(Failing(kind, BackgroundJobState.Failed, id, at, at, 700 + i));
        }
    }

    private void BuildWaiting(int failedCount)
    {
        // Someone is signing in right now.
        Add(BackgroundJobState.Processing, Email, now.AddMilliseconds(-1_200), 9);
        Add(BackgroundJobState.Processing, Sms, now.AddMilliseconds(-1_150), 9);
        //#if (notification == true)
        Add(BackgroundJobState.Enqueued, Push, now.AddMilliseconds(-1_100), 9);
        //#endif
        Add(BackgroundJobState.Enqueued, Email, now.AddMilliseconds(-300), 14, Topic.NewSignIn);

        // App settings were saved two minutes ago, which purges every cached response once each server has read them (AppSettingsController).
        Add(BackgroundJobState.Scheduled, PurgeAll, now.AddMinutes(9), 16, createdAt: now.AddMinutes(-2));

        if (failedCount > 0)
        {
            var failedAt = now.AddSeconds(-10);
            jobs[BackgroundJobState.Scheduled].Add(Failing(Email, BackgroundJobState.Scheduled, NextId(), failedAt.AddSeconds(DelayOf(Email, 1)), failedAt, 19, failedRuns: 1, reason: RetryReason(Email, 1)));
        }

        // An email or a text is deleted when its retries run out; the others stay failed until someone deletes them on this page.
        for (var i = 0; i < 8; i++)
        {
            var at = now.AddHours(-(1 + i * 2.3));
            var kind = i % 2 is 0 ? (i % 4 is 0 ? Email : Sms) : FailingKinds[i / 2 % FailingKinds.Length];

            jobs[BackgroundJobState.Deleted].Add(kind.DeleteWhenExceeded
                ? Failing(kind, BackgroundJobState.Deleted, NextId(), at, at.AddMilliseconds(-1), 30 + i, reason: "Exceeded the maximum number of retry attempts.")
                : Failing(kind, BackgroundJobState.Deleted, NextId(), at, at.AddMinutes(-(20 + i * 7)), 30 + i));
        }

        foreach (var list in jobs.Values)
        {
            list.Sort((a, b) => b.At.CompareTo(a.At));
        }

        jobs[BackgroundJobState.Scheduled].Reverse();
    }

    private void Add(BackgroundJobState state, Kind kind, DateTimeOffset at, int seed, Topic topic = Topic.SignInCode, DateTimeOffset? createdAt = null)
    {
        jobs[state].Add(new()
        {
            Id = NextId(),
            Kind = kind,
            Topic = topic,
            Seed = seed,
            State = state,
            At = at,
            CreatedAt = createdAt ?? (state is BackgroundJobState.Processing ? at.AddMilliseconds(-LatencyMs) : at)
        });
    }

    /// <summary>A job whose last run failed at <paramref name="failedAt"/>, by default after every retry its [AutomaticRetry] allows.</summary>
    private static Job Failing(Kind kind, BackgroundJobState state, string id, DateTimeOffset at, DateTimeOffset failedAt, int seed, int? failedRuns = null, string? reason = null)
    {
        var runs = failedRuns ?? kind.Attempts + 1;

        return new()
        {
            Id = id,
            Kind = kind,
            Topic = (Topic)(seed % Events.Length),
            Seed = seed,
            State = state,
            At = at,
            CreatedAt = failedAt - RunsTook(kind, runs),
            FailedRuns = runs,
            Reason = reason
        };
    }

    /// <summary>From a job's creation to the end of its run number <paramref name="runs"/>, with the waits for its retries between.</summary>
    private static TimeSpan RunsTook(Kind kind, int runs)
        => TimeSpan.FromMilliseconds(runs * (LatencyMs + kind.TookMs)) + TimeSpan.FromSeconds(Enumerable.Range(1, Math.Max(runs - 1, 0)).Sum(retry => DelayOf(kind, retry)));

    /// <summary>The seconds Hangfire waits before a retry: the job's own delays, or its default, which grows with each attempt.</summary>
    private static int DelayOf(Kind kind, int retry)
        => kind.Delays is { Length: > 0 } delays ? delays[Math.Min(retry, delays.Length) - 1] : (int)Math.Pow(retry - 1, 4) + 15 + 15 * retry;

    /// <summary>As Hangfire's AutomaticRetryAttribute writes it, with the exception's message cut at 50 characters.</summary>
    private static string RetryReason(Kind kind, int retry)
    {
        var message = kind.Failure?.Message ?? string.Empty;

        return $"Retry attempt {retry} of {kind.Attempts}: {(message.Length > 50 ? $"{message[..49]}…" : message)}";
    }

    /// <summary>
    /// The last day's failures are the failed list's, each in its hour; before it, a few now and then, which have since been
    /// deleted.
    /// </summary>
    private void BuildFailedHistory(string? failures)
    {
        for (var i = 0; i < hourlyFailed.Length; i++)
        {
            var hoursAgo = hourlyFailed.Length - 1 - i;

            hourlyFailed[i] = hoursAgo < 24 || failures is NoFailures ? 0 : i % (failures is ManyFailures ? 5 : 19) is 0 ? 1 : 0;
        }

        foreach (var job in jobs[BackgroundJobState.Failed])
        {
            hourlyFailed[(int)Math.Floor((job.At - FirstHour).TotalHours)]++;
        }
    }

    /// <summary>How often each cron of <see cref="RecurringKinds"/> runs; each starts from midnight.</summary>
    private static TimeSpan IntervalOf(string cron) => cron switch
    {
        "*/5 * * * *" => TimeSpan.FromMinutes(5),
        "0 * * * *" => TimeSpan.FromHours(1),
        _ => TimeSpan.FromDays(1)
    };

    private static DateTimeOffset LastRunOf(string cron, DateTimeOffset at) => at.AddTicks(-(at.UtcTicks % IntervalOf(cron).Ticks));

    private List<RecurringJobDto> BuildRecurring()
    {
        return [.. RecurringKinds.Select(entry =>
        {
            var last = LastRunOf(entry.Cron, now);

            return new RecurringJobDto
            {
                Id = entry.Id,
                Name = KindName(entry.Kind),
                Cron = entry.Cron,
                TimeZone = "UTC",
                Queue = Queue,
                LastExecution = last,
                LastJobId = jobs[BackgroundJobState.Succeeded].FirstOrDefault(job => job.Kind == entry.Kind)?.Id,
                LastJobState = "Succeeded",
                NextExecution = last + IntervalOf(entry.Cron)
            };
        })];
    }

    private BackgroundJobDto Row(Job job) => new()
    {
        Id = job.Id,
        State = job.State,
        Name = KindName(job.Kind),
        Queue = Queue,
        At = job.At,
        Duration = job.State is BackgroundJobState.Succeeded ? TimeSpan.FromMilliseconds(job.Kind.TookMs + job.Seed % 9 * 23) : null,
        Error = job.State is BackgroundJobState.Failed && job.Kind.Failure is { } failure ? $"{failure.Type.Split('.')[^1]}: {failure.Message}" : null
    };

    private BackgroundJobDetailsDto Details(Job job) => new()
    {
        Id = job.Id,
        Name = KindName(job.Kind),
        State = job.State,
        Queue = Queue,
        CreatedAt = job.CreatedAt,
        ExpireAt = job.State is BackgroundJobState.Succeeded or BackgroundJobState.Deleted ? job.At.AddDays(1) : null,
        Arguments = job.Kind.Args(job.Topic, job.Seed, job.CreatedAt),
        History = History(job)
    };

    /// <summary>Every state the job has been in, newest first.</summary>
    private List<BackgroundJobStateChangeDto> History(Job job)
    {
        // A scheduled job reached its state when it was created, or when the run it retries failed; the time it shows is the one it waits for.
        var reachedAt = job.State is BackgroundJobState.Scheduled && job.Earlier.Count is 0
            ? job.CreatedAt + RunsTook(job.Kind, job.FailedRuns) + (job.FailedRuns > 0 ? TimeSpan.FromMilliseconds(1) : TimeSpan.Zero)
            : job.At;
        var reason = job.Reason ?? (job.State is BackgroundJobState.Failed ? FailedReason : null);
        var current = Change(job.State, reachedAt, reason, job, enqueueAt: job.At);

        return [.. (job.Earlier.Count > 0 ? job.Earlier : PastOf(job)).Prepend(current).OrderByDescending(change => change.At)];
    }

    /// <summary>The states before a job's current one: its runs, the failure of each and the retry that followed, as Hangfire records them.</summary>
    private static IEnumerable<BackgroundJobStateChangeDto> PastOf(Job job)
    {
        if (job.State is BackgroundJobState.Enqueued || (job.State is BackgroundJobState.Scheduled && job.FailedRuns is 0))
            yield break;

        var at = job.CreatedAt;

        yield return new() { State = "Enqueued", At = at, Reason = IsRecurring(job.Kind) ? "Triggered by recurring job scheduler" : null, Data = new() { ["Queue"] = Queue } };

        for (var run = 1; run <= job.FailedRuns; run++)
        {
            at = at.AddMilliseconds(LatencyMs);
            yield return Change(BackgroundJobState.Processing, at, null, job);
            at = at.AddMilliseconds(job.Kind.TookMs);

            var isLast = run == job.FailedRuns;

            if (isLast && job.State is BackgroundJobState.Failed)
                yield break;

            yield return Change(BackgroundJobState.Failed, at, FailedReason, job);

            if (isLast)
                yield break;

            var delay = DelayOf(job.Kind, run);
            yield return Change(BackgroundJobState.Scheduled, at.AddMilliseconds(1), RetryReason(job.Kind, run), job, enqueueAt: at.AddSeconds(delay));
            at = at.AddSeconds(delay);
            yield return new() { State = "Enqueued", At = at, Reason = "Triggered by DelayedJobScheduler", Data = new() { ["Queue"] = Queue } };
        }

        if (job.State is BackgroundJobState.Succeeded)
        {
            yield return Change(BackgroundJobState.Processing, job.At.AddMilliseconds(-job.Kind.TookMs), null, job);
        }
    }

    private static BackgroundJobStateChangeDto Change(BackgroundJobState state, DateTimeOffset at, string? reason, Job job, DateTimeOffset? enqueueAt = null) => new()
    {
        State = state.ToString(),
        At = at,
        Reason = reason,
        Data = state switch
        {
            BackgroundJobState.Succeeded => new()
            {
                ["Latency"] = (job.Seed % 13 * 7 + 4).ToString(CultureInfo.InvariantCulture),
                ["PerformanceDuration"] = (job.Kind.TookMs + job.Seed % 9 * 23).ToString(CultureInfo.InvariantCulture)
            },
            BackgroundJobState.Processing => new() { ["ServerId"] = Servers[job.Seed % 2], ["WorkerId"] = $"{job.Seed % 10}" },
            BackgroundJobState.Failed when job.Kind.Failure is { } failure => FailureData(failure, job),
            BackgroundJobState.Enqueued => new() { ["Queue"] = Queue },
            BackgroundJobState.Scheduled => new() { ["EnqueueAt"] = (enqueueAt ?? at).ToString("o", CultureInfo.InvariantCulture) },
            _ => []
        }
    };

    private static Dictionary<string, string?> FailureData((string Type, string Message) failure, Job job) => new()
    {
        ["ExceptionType"] = failure.Type,
        ["ExceptionMessage"] = failure.Message,
        ["ExceptionDetails"] = $"""
            {failure.Type}: {failure.Message}
               at Boilerplate.Server.Api.{job.Kind.Folder.Replace('/', '.')}.{job.Kind.Type}.{job.Kind.Method}() in /src/Server/Boilerplate.Server.Api/{job.Kind.Folder}/{job.Kind.Type}.cs:line 42
               at System.Runtime.CompilerServices.AsyncMethodBuilderCore.Start[TStateMachine](TStateMachine& stateMachine)
               at Hangfire.Server.CoreBackgroundJobPerformer.InvokeOnTaskScheduler(PerformContext context, BackgroundJobMethod method, Func`2 getTaskFunc)
               at Hangfire.Server.CoreBackgroundJobPerformer.InvokeMethod(PerformContext context, Object instance, Object[] arguments)
            """,
        ["ServerId"] = Servers[job.Seed % 2]
    };

    private static bool Happens(long minute, int salt, int oneIn, int hourOfDay) => Mix(minute * 131 + salt) % (ulong)(oneIn * 9) < (ulong)Busy[hourOfDay];

    private static int SeedOf(long minute, int salt) => (int)(Mix(minute * 31 + salt) % 1_000_000);

    /// <summary>A stable, well spread number for a value (SplitMix64), so the same minute always gets the same jobs.</summary>
    private static ulong Mix(long value)
    {
        unchecked
        {
            var x = (ulong)value + 0x9E3779B97F4A7C15;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EB;
            return x ^ (x >> 31);
        }
    }

    private static string PersonOf(int seed) => People[seed % People.Length];

    private static string NameOf(string email) => char.ToUpperInvariant(email[0]) + email[1..email.IndexOf('@')];

    private static string PhoneOf(int seed) => $"+1202555{seed % 100 + 100:D4}";

    private static string Code(int seed, int salt) => (Mix(seed * 7L + salt) % 900_000 + 100_000).ToString(CultureInfo.InvariantCulture);

    private static string NewSignInText(int seed)
        => $"New sign-in to your account from {Devices[seed % Devices.Length]} ({Ips[seed % Ips.Length]}). Not you? Review your sessions: https://{AppHost}/settings/sessions";

    private static string[] EmailArgs(Topic topic, int seed, DateTimeOffset at)
    {
        var to = PersonOf(seed);
        var name = NameOf(to);
        var code = Code(seed, 1);
        var (subject, line) = topic switch
        {
            Topic.SignInCode => ($"{code} is your Boilerplate sign-in code", $"Your sign-in code is <b>{code}</b>."),
            Topic.NewSignIn => ("New sign-in to your account", NewSignInText(seed)),
            Topic.ConfirmEmail => ($"{code} is your Boilerplate confirmation code", $"Your confirmation code is <b>{code}</b>."),
            Topic.TwoFactor => ($"{code} is your Boilerplate 2FA code", $"Your 2FA code is <b>{code}</b>."),
            _ => ($"{code} is your Boilerplate password reset code", $"Your password reset code is <b>{code}</b>.")
        };

        return [to, name, subject, $"<!DOCTYPE html><html><body style=\"font-family:sans-serif\"><h1>Boilerplate</h1><p>Hi {name},</p><p>{line}</p></body></html>", "null", "<CancellationToken>"];
    }

    private static string[] SmsArgs(Topic topic, int seed, DateTimeOffset at)
    {
        var code = Code(seed, 2);
        var text = topic is Topic.NewSignIn ? NewSignInText(seed) : $"{code} is your code in Boilerplate.\n@{AppHost} #{code}";

        return [PhoneOf(seed), text, "null", "<CancellationToken>"];
    }

    //#if (notification == true)
    private static string[] PushArgs(Topic topic, int seed, DateTimeOffset at)
    {
        var message = topic is Topic.NewSignIn ? NewSignInText(seed) : $"{Code(seed, 3)} is your code in Boilerplate.";
        var ids = seed % 4 is 0 ? $"[\n  {seed % 900 + 40},\n  {seed % 900 + 57}\n]" : $"[\n  {seed % 900 + 40}\n]";

        return [ids, $$"""
            {
              "message": "{{message}}",
              "userRelatedPush": true
            }
            """, "null", "<CancellationToken>"];
    }
    //#endif

    private static string[] PhoneCodeArgs(Topic topic, int seed, DateTimeOffset at)
    {
        // Split, so the seeded password's token, which the template replaces in every project, isn't in it.
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz01234" + "56789-_";
        var protectedCode = "CfDJ8" + string.Concat(Enumerable.Range(0, 150).Select(i => alphabet[(int)(Mix(seed * 1_000L + i) % 64)]));

        return [seed % 2 is 0 ? "1" : "0", PhoneOf(seed), protectedCode, $"\"{at.AddMinutes(2).ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFFzzz", CultureInfo.InvariantCulture)}\"", "<CancellationToken>"];
    }

    //#if (cloudflare == true)
    private static string[] CachePurgeArgs(Topic topic, int seed, DateTimeOffset at)
    {
        var attachmentId = new Guid((uint)Mix(seed), (ushort)(seed % 65_536), 0x4c2d, 0x9e, 0x13, 0x5f, 0x60, 0x7a, 0x8b, 0x9c, (byte)(seed % 256));

        return [$"[\n  \"attachment-{attachmentId:D}\"\n]", "null", "<CancellationToken>"];
    }
    //#endif
}
