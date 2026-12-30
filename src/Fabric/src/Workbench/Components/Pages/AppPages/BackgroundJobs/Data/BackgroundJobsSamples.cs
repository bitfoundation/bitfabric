using Bit.Fabric.Shared.Features.BackgroundJobs;
using Bit.Fabric.Shared.Features.BackgroundJobs.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;

/// <summary>
/// The Background jobs page's sample world: bit Fabric's own jobs over the last day - the probes and escalations every
/// minute, the clean-ups, the scans, the emails, texts and pushes - on two servers, with the recurring jobs
/// Program.Middlewares.ScheduleAppRecurringJobs schedules. The times count back from now, so "2 min ago" stays true; the
/// rest is the same on every run. The Failures and Servers switches pick how bad things are.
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

    /// <summary>The newest failed job's id, which the Job switch opens.</summary>
    public const string NewestFailedId = "48190";

    private const string Queue = "default";
    private const int NewestId = 48230;

    private sealed record Kind(string Type, string Method, Func<int, string[]> Args, int TookMs, string? Result = null);

    private sealed class Job
    {
        public required string Id { get; init; }
        public required Kind Kind { get; init; }
        public required int Seed { get; init; }
        public BackgroundJobState State { get; set; }
        public DateTimeOffset At { get; set; }
        public DateTimeOffset CreatedAt { get; init; }
        public (string Type, string Message)? Failure { get; init; }
        /// <summary>Why it reached its state, such as a retry's attempt.</summary>
        public string? Reason { get; init; }
        public List<BackgroundJobStateChangeDto> Earlier { get; } = [];
    }

    private static readonly string[] Servers = ["fabric-api-7f9c4b6d8-x2kqp:1:3a6e1c2b", "fabric-api-7f9c4b6d8-m8wzt:1:9d40f7a5"];

    private static readonly string[] People = ["maya@example.com", "daniel@example.com", "saleh@example.com", "zahra@example.com"];
    private static readonly string[] Projects = ["shop.example.com", "booking.example.com", "app.example.org", "clinic.example.net"];

    private static readonly Kind Probe = new("ProjectProbeJobRunner", "ProbeAll", _ => ["<CancellationToken>"], 820);
    private static readonly Kind Escalate = new("ProjectEscalationJobRunner", "Escalate", _ => ["<CancellationToken>"], 140);
    private static readonly Kind ScanDue = new("ProjectScanWeeklyJobRunner", "ScheduleDue", _ => ["<CancellationToken>"], 260);
    private static readonly Kind ImagesRetention = new("AiChatImagesRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 95);
    private static readonly Kind Scan = new("ProjectScanJobRunner", "Run", seed => [$"\"{new Guid(seed, 0x4a1b, 0x4c2d, [0x9e, 0x13, 0x5f, 0x60, 0x7a, 0x8b, 0x9c, 0x0d]):D}\"", "<CancellationToken>"], 14_300);
    private static readonly Kind Purge = new("ResponseCacheService", "PurgeCacheTags", _ => ["[\n  \"all-responses-production\"\n]"], 60);
    private static readonly Kind PurgePending = new("CachePurgeJobRunner", "PurgePending", _ => ["<CancellationToken>"], 380);

    private static readonly Kind Email = new("EmailServiceJobsRunner", "SendEmailJob", seed =>
    [
        People[seed % People.Length],
        NameOf(People[seed % People.Length]),
        seed % 3 is 0 ? "Your sign-in code" : seed % 3 is 1 ? "shop.example.com is down" : "Your weekly scan report",
        "<!DOCTYPE html><html><body style=\"font-family:sans-serif\"><h1>bit Fabric</h1><p>Hi,</p><p>…</p></body></html>",
        "null",
        "<CancellationToken>"
    ], 1_900);

    private static readonly Kind Sms = new("PhoneServiceJobsRunner", "SendSms", seed => [$"+3197010{seed % 900_000 + 100_000:D6}", "shop.example.com is down since 14:02. Reply 1 to acknowledge.", "null", "<CancellationToken>"], 1_300);

    private static readonly Kind Push = new("PushNotificationJobRunner", "RequestPush", seed => [$"[{seed % 40 + 3},{seed % 40 + 9}]", "{\"title\":\"shop.example.com is back up\",\"message\":\"It was down for 4 minutes.\",\"pageUrl\":\"/projects\"}"], 650);

    private static readonly (string Type, string Message)[] Failures =
    [
        ("System.Net.Mail.SmtpException", "Mailbox unavailable. The server response was: 5.1.1 <old.address@example.com>: Recipient address rejected"),
        ("System.Net.Http.HttpRequestException", "The SSL connection could not be established, see inner exception. (clinic.example.net:443)"),
        ("System.Net.Http.HttpRequestException", "Response status code does not indicate success: 400 (Bad Request): The 'To' number is not a valid phone number."),
        ("System.TimeoutException", "The operation has timed out after 00:01:40."),
        ("Npgsql.NpgsqlException", "Exception while reading from stream")
    ];

    private readonly DateTimeOffset now;
    private readonly bool serversStopped;
    private readonly Dictionary<BackgroundJobState, List<Job>> jobs = Enum.GetValues<BackgroundJobState>().ToDictionary(state => state, _ => new List<Job>());
    private readonly List<RecurringJobDto> recurring;
    private readonly long[] hourlySucceeded = new long[24 * 7];
    private readonly long[] hourlyFailed = new long[24 * 7];
    private int nextId = NewestId + 1;

    public BackgroundJobsSamples(string? failures, string? servers)
    {
        now = DateTimeOffset.UtcNow;
        serversStopped = servers is ServersStopped;

        var failedCount = failures switch { NoFailures => 0, ManyFailures => 27, _ => 3 };

        BuildSucceeded();
        BuildFailed(failedCount);
        BuildWaiting(failedCount);
        BuildHistory(failures);

        recurring = BuildRecurring(failures);
    }

    private static string KindName(Kind kind) => $"{kind.Type}.{kind.Method}";

    private static string NameOf(string email) => char.ToUpperInvariant(email[0]) + email[1..email.IndexOf('@')];

    /// <summary>The servers' queue and the servers themselves, which run whether or not a job ever did.</summary>
    private List<BackgroundJobQueueDto> Queues(long length) => [new() { Name = Queue, Length = length, Fetched = 0 }];

    private List<BackgroundJobServerDto> RunningServers => serversStopped ? [] :
    [
        new() { Name = Servers[0], Workers = 20, Queues = [Queue], StartedAt = now.AddDays(-3).AddHours(-4), Heartbeat = DateTimeOffset.UtcNow.AddSeconds(-6) },
        new() { Name = Servers[1], Workers = 20, Queues = [Queue], StartedAt = now.AddDays(-3).AddHours(-4).AddMinutes(1), Heartbeat = DateTimeOffset.UtcNow.AddSeconds(-11) }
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
        var hour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);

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
            var dayIndex = (int)Math.Floor((hour.AddHours(i - (hourlySucceeded.Length - 1)) - day0).TotalDays);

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
            job.Earlier.Insert(0, Change(job.State, job.At, null, job));
            job.State = BackgroundJobState.Enqueued;
            job.At = DateTimeOffset.UtcNow;
            jobs[BackgroundJobState.Enqueued].Insert(0, job);
        }
    }

    public void Delete(string[] ids)
    {
        foreach (var job in Take(ids))
        {
            job.Earlier.Insert(0, Change(job.State, job.At, null, job));
            job.State = BackgroundJobState.Deleted;
            job.At = DateTimeOffset.UtcNow;
            jobs[BackgroundJobState.Deleted].Insert(0, job);
        }
    }

    public void Trigger(string recurringId)
    {
        var entry = recurring.FirstOrDefault(job => job.Id == recurringId);
        var kind = RecurringKinds.FirstOrDefault(pair => pair.Id == recurringId).Kind;

        if (entry is null || kind is null)
            return;

        var job = NewJob(kind, BackgroundJobState.Enqueued, DateTimeOffset.UtcNow, nextId, reason: "Triggered using recurring job manager");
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

    private Job NewJob(Kind kind, BackgroundJobState state, DateTimeOffset at, int seed, string? reason = null) => new()
    {
        Id = (nextId++).ToString(CultureInfo.InvariantCulture),
        Kind = kind,
        Seed = seed,
        State = state,
        At = at,
        // A scheduled job was created a while before the time it waits for.
        CreatedAt = state is BackgroundJobState.Scheduled ? now.AddMinutes(-(seed % 9 + 2)) : at.AddMilliseconds(-kind.TookMs - 40),
        Reason = reason
    };

    /// <summary>A day of the jobs that run on their own and the ones people's actions start, newest first.</summary>
    private void BuildSucceeded()
    {
        List<(DateTimeOffset At, Kind Kind, int Seed)> runs = [];

        for (var minute = 1; minute <= 24 * 60; minute++)
        {
            var at = now.AddMinutes(-minute);
            var minuteStart = new DateTimeOffset(at.Year, at.Month, at.Day, at.Hour, at.Minute, 0, TimeSpan.Zero);

            runs.Add((minuteStart.AddMilliseconds(Probe.TookMs + minute % 7 * 31), Probe, minute));
            runs.Add((minuteStart.AddMilliseconds(Escalate.TookMs + minute % 5 * 17), Escalate, minute));

            if (minuteStart.Minute is 0)
            {
                runs.Add((minuteStart.AddMilliseconds(ScanDue.TookMs), ScanDue, minute));
                runs.Add((minuteStart.AddMilliseconds(ImagesRetention.TookMs + 400), ImagesRetention, minute));
            }

            if (minute % 37 is 0)
                runs.Add((at.AddSeconds(13), Email, minute));
            if (minute % 53 is 0)
                runs.Add((at.AddSeconds(29), Push, minute));
            if (minute % 131 is 0)
                runs.Add((at.AddSeconds(41), Scan, minute));
            if (minute % 211 is 0)
                runs.Add((at.AddSeconds(7), Sms, minute));
        }

        var id = 47_000;

        foreach (var (at, kind, seed) in runs.OrderByDescending(run => run.At))
        {
            jobs[BackgroundJobState.Succeeded].Add(new()
            {
                Id = (id--).ToString(CultureInfo.InvariantCulture),
                Kind = kind,
                Seed = seed,
                State = BackgroundJobState.Succeeded,
                At = at,
                CreatedAt = at.AddMilliseconds(-kind.TookMs - 35)
            });
        }
    }

    private void BuildFailed(int count)
    {
        Kind[] kinds = [Email, Scan, Sms, Scan, Email];

        for (var i = 0; i < count; i++)
        {
            var kind = kinds[i % kinds.Length];
            // A bad hour this afternoon, two to three hours ago, on top of the usual few.
            var at = i < 3 ? now.AddMinutes(-(4 + i * 47)) : now.AddMinutes(-(125 + i * 2));
            var job = new Job
            {
                Id = (int.Parse(NewestFailedId, CultureInfo.InvariantCulture) - i * 3).ToString(CultureInfo.InvariantCulture),
                Kind = kind,
                Seed = 700 + i,
                State = BackgroundJobState.Failed,
                At = at,
                CreatedAt = at.AddMinutes(-1).AddSeconds(-5),
                Failure = kind == Email ? Failures[0] : kind == Sms ? Failures[2] : i % 2 is 0 ? Failures[1] : Failures[3]
            };

            jobs[BackgroundJobState.Failed].Add(job);
        }
    }

    private void BuildWaiting(int failedCount)
    {
        Add(BackgroundJobState.Processing, Probe, now.AddSeconds(-3), 11);
        Add(BackgroundJobState.Processing, Scan, now.AddSeconds(-41), 12);

        Add(BackgroundJobState.Enqueued, Email, now.AddSeconds(-2), 13);
        Add(BackgroundJobState.Enqueued, Push, now.AddSeconds(-2), 14);
        Add(BackgroundJobState.Enqueued, Email, now.AddSeconds(-1), 15);

        Add(BackgroundJobState.Scheduled, Purge, now.AddMinutes(3), 16);
        Add(BackgroundJobState.Scheduled, Scan, now.AddMinutes(12), 17);
        Add(BackgroundJobState.Scheduled, Scan, now.AddMinutes(58), 18);

        if (failedCount > 0)
        {
            var retry = NewJob(Email, BackgroundJobState.Scheduled, now.AddMinutes(1).AddSeconds(20), 19, $"Retry attempt 1 of 10: {Failures[0].Message}");
            retry.Earlier.Add(new() { State = "Failed", At = now.AddSeconds(-40), Reason = "An exception occurred during performance of the job.", Data = FailureData(Failures[0], retry) });
            retry.Earlier.Add(new() { State = "Processing", At = now.AddSeconds(-42), Data = new() { ["ServerId"] = Servers[0] } });
            retry.Earlier.Add(new() { State = "Enqueued", At = now.AddSeconds(-43), Data = new() { ["Queue"] = Queue } });
            jobs[BackgroundJobState.Scheduled].Add(retry);
        }

        for (var i = 0; i < 12; i++)
        {
            Add(BackgroundJobState.Deleted, i % 3 is 0 ? Sms : Scan, now.AddHours(-(1 + i * 1.7)), 30 + i);
        }

        foreach (var list in jobs.Values)
        {
            list.Sort((a, b) => b.At.CompareTo(a.At));
        }

        jobs[BackgroundJobState.Scheduled].Reverse();
    }

    private Job Add(BackgroundJobState state, Kind kind, DateTimeOffset at, int seed)
    {
        var job = NewJob(kind, state, at, seed);
        jobs[state].Add(job);
        return job;
    }

    /// <summary>
    /// Steady runs every hour for a week. The last day's failures are the failed list's, each in its hour; before it, a few
    /// now and then, which Hangfire has since deleted.
    /// </summary>
    private void BuildHistory(string? failures)
    {
        var hour = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);

        for (var i = 0; i < hourlySucceeded.Length; i++)
        {
            var hoursAgo = hourlySucceeded.Length - 1 - i;
            var hourOfDay = (now.Hour - hoursAgo % 24 + 24) % 24;
            var busy = hourOfDay is >= 7 and <= 19 ? 14 : 0;

            hourlySucceeded[i] = 124 + busy + (i * 37 % 11);
            hourlyFailed[i] = hoursAgo < 24 || failures is NoFailures ? 0 : i % (failures is ManyFailures ? 5 : 19) is 0 ? 1 : 0;
        }

        hourlySucceeded[^1] = now.Minute * 2 + now.Minute / 9;

        foreach (var job in jobs[BackgroundJobState.Failed])
        {
            var hoursAgo = (int)Math.Floor((hour - job.At).TotalHours) + 1;

            if (job.At >= hour)
            {
                hoursAgo = 0;
            }

            if (hoursAgo < 24)
            {
                hourlyFailed[^(hoursAgo + 1)]++;
            }
        }
    }

    private static readonly (string Id, Kind Kind, string Cron)[] RecurringKinds =
    [
        ("UserSessionsRetentionJobRunner", new("UserSessionsRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 310), "0 0 * * *"),
        ("AuditEntriesRetentionJobRunner", new("AuditEntriesRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 520), "0 0 * * *"),
        ("UnconfirmedUsersRetentionJobRunner", new("UnconfirmedUsersRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 180), "0 0 * * *"),
        ("OAuthRetentionJobRunner", new("OAuthRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 120), "0 0 * * *"),
        ("PushSubscriptionsRetentionJobRunner", new("PushSubscriptionsRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 90), "0 0 * * *"),
        ("ProjectTrialsRetentionJobRunner", new("ProjectTrialsRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 140), "0 0 * * *"),
        ("EvaluationConcernsRetentionJobRunner", new("EvaluationConcernsRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 60), "0 0 * * *"),
        ("AiChatImagesRetentionJobRunner", ImagesRetention, "0 * * * *"),
        ("CachePurgeJobRunner", PurgePending, "*/5 * * * *"),
        ("ProjectProbeJobRunner", Probe, "* * * * *"),
        ("ProjectEscalationJobRunner", Escalate, "* * * * *"),
        ("ProjectProbesRetentionJobRunner", new("ProjectProbesRetentionJobRunner", "EnforceRetention", _ => ["<CancellationToken>"], 2_400), "0 0 * * *"),
        ("ProjectScanWeeklyJobRunner", ScanDue, "0 * * * *"),
        ("ProjectScansEmailJobRunner", new("ProjectScansEmailJobRunner", "SendWeekly", _ => ["<CancellationToken>"], 3_100), "0 7 * * 1")
    ];

    private List<RecurringJobDto> BuildRecurring(string? failures)
    {
        var minute = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, TimeSpan.Zero);
        var hour = minute.AddMinutes(-minute.Minute);
        var midnight = hour.AddHours(-hour.Hour);
        var monday = midnight.AddDays(-(((int)midnight.DayOfWeek + 6) % 7)).AddHours(7);
        if (monday > now)
        {
            monday = monday.AddDays(-7);
        }

        List<RecurringJobDto> list = [.. RecurringKinds.Select(entry =>
        {
            var (last, next) = entry.Cron switch
            {
                "* * * * *" => (minute, minute.AddMinutes(1)),
                "0 * * * *" => (hour, hour.AddHours(1)),
                "0 7 * * 1" => (monday, monday.AddDays(7)),
                _ => (midnight, midnight.AddDays(1))
            };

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
                NextExecution = next
            };
        })];

        if (failures is not NoFailures)
        {
            list.First(job => job.Id == "ProjectScanWeeklyJobRunner").LastJobState = "Failed";
        }

        if (failures is ManyFailures)
        {
            list.First(job => job.Id == "ProjectProbesRetentionJobRunner").LastJobState = "Failed";
            list.Add(new()
            {
                Id = "ProjectUptimeJobRunner",
                Cron = "*/5 * * * *",
                TimeZone = "UTC",
                Queue = Queue,
                Error = "Could not load type 'Bit.Fabric.Server.Api.Features.Monitoring.ProjectUptimeJobRunner' from assembly 'Bit.Fabric.Server.Api'."
            });
        }

        return list;
    }

    private BackgroundJobDto Row(Job job) => new()
    {
        Id = job.Id,
        State = job.State,
        Name = KindName(job.Kind),
        Queue = Queue,
        At = job.At,
        Duration = job.State is BackgroundJobState.Succeeded ? TimeSpan.FromMilliseconds(job.Kind.TookMs + job.Seed % 9 * 23) : null,
        Error = job.State is BackgroundJobState.Failed && job.Failure is { } failure ? $"{failure.Type.Split('.')[^1]}: {failure.Message}" : null
    };

    private BackgroundJobDetailsDto Details(Job job)
    {
        // A scheduled job reached its state when it was created; the time it shows is the one it waits for.
        var reachedAt = job.State is BackgroundJobState.Scheduled ? job.Earlier.FirstOrDefault()?.At.AddMilliseconds(1) ?? job.CreatedAt : job.At;
        var reason = job.Reason ?? (job.State is BackgroundJobState.Failed ? "An exception occurred during performance of the job." : null);

        List<BackgroundJobStateChangeDto> history = [Change(job.State, reachedAt, reason, job), .. job.Earlier];

        if (job.Earlier.Count is 0)
        {
            var started = job.At.AddMilliseconds(-job.Kind.TookMs);

            if (job.State is BackgroundJobState.Succeeded or BackgroundJobState.Failed)
            {
                history.Add(Change(BackgroundJobState.Processing, started, null, job));
            }

            if (job.State is BackgroundJobState.Failed)
            {
                var firstTry = started.AddMinutes(-1);
                history.Add(new() { State = "Scheduled", At = firstTry.AddMilliseconds(1), Reason = $"Retry attempt 1 of 1: {job.Failure?.Message}", Data = new() { ["EnqueueAt"] = started.ToString("o", CultureInfo.InvariantCulture) } });
                history.Add(new() { State = "Failed", At = firstTry, Reason = "An exception occurred during performance of the job.", Data = FailureData(job.Failure!.Value, job) });
                history.Add(Change(BackgroundJobState.Processing, firstTry.AddMilliseconds(-job.Kind.TookMs), null, job));
            }

            if (job.State is not (BackgroundJobState.Enqueued or BackgroundJobState.Scheduled))
            {
                var isRecurring = RecurringKinds.Any(pair => pair.Kind == job.Kind);
                history.Add(new() { State = "Enqueued", At = job.CreatedAt, Reason = isRecurring ? "Triggered by recurring job scheduler" : null, Data = new() { ["Queue"] = Queue } });
            }
        }

        return new()
        {
            Id = job.Id,
            Name = KindName(job.Kind),
            State = job.State,
            Queue = Queue,
            CreatedAt = job.CreatedAt,
            ExpireAt = job.State is BackgroundJobState.Succeeded or BackgroundJobState.Deleted ? job.At.AddDays(1) : null,
            Arguments = job.Kind.Args(job.Seed),
            History = [.. history.OrderByDescending(change => change.At)]
        };
    }

    private BackgroundJobStateChangeDto Change(BackgroundJobState state, DateTimeOffset at, string? reason, Job job) => new()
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
            BackgroundJobState.Processing => new() { ["ServerId"] = Servers[job.Seed % 2], ["WorkerId"] = $"{job.Seed % 20}" },
            BackgroundJobState.Failed when job.Failure is { } failure => FailureData(failure, job),
            BackgroundJobState.Enqueued => new() { ["Queue"] = Queue },
            BackgroundJobState.Scheduled => new() { ["EnqueueAt"] = at.ToString("o", CultureInfo.InvariantCulture) },
            _ => []
        }
    };

    private static Dictionary<string, string?> FailureData((string Type, string Message) failure, Job job) => new()
    {
        ["ExceptionType"] = failure.Type,
        ["ExceptionMessage"] = failure.Message,
        ["ExceptionDetails"] = $"""
            {failure.Type}: {failure.Message}
               at Bit.Fabric.Server.Api.Infrastructure.Services.{job.Kind.Type}.{job.Kind.Method}() in /src/Server/Bit.Fabric.Server.Api/Infrastructure/Services/{job.Kind.Type}.cs:line 42
               at System.Runtime.CompilerServices.AsyncMethodBuilderCore.Start[TStateMachine](TStateMachine& stateMachine)
               at Hangfire.Server.CoreBackgroundJobPerformer.InvokeOnTaskScheduler(PerformContext context, BackgroundJobMethod method, Func`2 getTaskFunc)
               at Hangfire.Server.CoreBackgroundJobPerformer.InvokeMethod(PerformContext context, Object instance, Object[] arguments)
            """,
        ["ServerId"] = Servers[0]
    };
}
