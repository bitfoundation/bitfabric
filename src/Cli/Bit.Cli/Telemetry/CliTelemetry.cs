using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text;
using Bit.Belemetry;
using Bit.Cli.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.Cli.Telemetry;

public sealed class CliTelemetry
{
    public const string SourceName = "Bit.Cli";

    public static readonly ActivitySource Source = new(SourceName, BuildInfo.Version);

    /// <summary>
    /// The runs as numbers, which add up where traces don't: how often each command and each of its steps runs, how it ends
    /// and how long it takes. Their tags are fields the root span carries at the errors level, so they follow its rules (See
    /// the README's Telemetry): never the install id, a usage field or anything of the project.
    /// </summary>
    public static readonly Meter Meter = new(SourceName, BuildInfo.Version);

    private static readonly Histogram<double> commandDuration = Meter.CreateHistogram<double>("bit.cli.command.duration", "s", "Runs of each command, by how they ended.", tags: null,
        advice: new() { HistogramBucketBoundaries = [0.5, 1, 2.5, 5, 10, 30, 60, 120, 300, 600, 1_200, 1_800, 3_600] });

    private static readonly Histogram<double> stepDuration = Meter.CreateHistogram<double>("bit.cli.step.duration", "s", "Steps of the commands, by how they ended.", tags: null,
        advice: new() { HistogramBucketBoundaries = [0.1, 0.5, 1, 2.5, 5, 10, 30, 60, 120, 300, 600, 1_200] });

    /// <summary>
    /// The share of the runs that went fine whose trace is kept; every run that failed is kept whole (See
    /// <see cref="RunSampler"/>). A <c>1 / N</c> ratio, so Application Insights counts each kept run as exactly N.
    /// </summary>
    public const double SamplingRatio = 0.05;

    /// <summary>How long the end of a run waits for its telemetry to leave, at most (See <see cref="CompleteAsync"/>).</summary>
    public static readonly TimeSpan FlushCap = TimeSpan.FromSeconds(1);

    /// <summary>The same, for a long-running command, a run in CI and a run that failed, whose report matters most.</summary>
    public static readonly TimeSpan LongFlushCap = TimeSpan.FromSeconds(2);

    private readonly ServiceProvider? services;
    private readonly RunSampler? sampler;
    private readonly AllowListProcessor? allowList;
    private readonly bool longFlush;
    private readonly List<Activity> endedSteps = [];
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();
    private TagList commandTags;
    private bool stepFailed;
    private bool completed;

    private CliTelemetry(TelemetryDecision decision, ServiceProvider? services, RunSampler? sampler, AllowListProcessor? allowList, bool longFlush)
    {
        Decision = decision;
        this.services = services;
        this.sampler = sampler;
        this.allowList = allowList;
        this.longFlush = longFlush;
    }

    public TelemetryDecision Decision { get; }

    public Activity? Root { get; private set; }

    public string? ErrorId => Root?.TraceId.ToHexString();

    public static CliTelemetry Disabled(TelemetryDecision decision) => new(decision, null, null, null, false);

    /// <param name="configure">
    /// A test's own exporters, such as Belemetry's in-memory one, in place of Application Insights, bit Fabric's OTLP
    /// endpoint or the log. With it, the run is recorded whatever <paramref name="decision"/> says.
    /// </param>
    /// <param name="endpoints">Where the run goes: this build's endpoints, unless a test gives its own.</param>
    public static CliTelemetry Start(TelemetryDecision decision, CliEnvironment environment, CliSettings settings, string command, bool longRunning, TextWriter logWriter,
        Action<BelemetryOptions>? configure = null, TelemetryEndpoints? endpoints = null)
    {
        endpoints ??= TelemetryEndpoints.OfThisBuild;

        if (decision.Reports is false && configure is null)
            return Disabled(decision);

        // The log shows every item, sampled or not.
        var sampler = new RunSampler(decision.Logs ? 1 : SamplingRatio) { ErrorsOnly = decision.Level is TelemetryLevel.Errors };
        var allowList = new AllowListProcessor(decision.Level);

        var collection = new ServiceCollection().AddBitBelemetryServices(options =>
        {
            options.Host = BelemetryHostKind.Hybrid;
            // The OTEL_* and APPLICATIONINSIGHTS_* variables a developer has set are their own app's, never bit's.
            options.UseEnvironmentVariables = false;
            options.ServiceName = "bit";
            options.ServiceVersion = BuildInfo.Version;
            // One resource for every run, so bit Fabric's Aspire dashboard lists bit once rather than once per run.
            options.ServiceInstanceId = "cli";

            // TelemetryDecision is the consent: whatever it lets through is granted, and nothing is kept on disk.
            options.Features = BelemetryFeatures.Errors | BelemetryFeatures.Traces | BelemetryFeatures.Metrics | BelemetryFeatures.UserTracking;
            options.Consent.Default = options.Features;
            options.Consent.Persist = false;
            options.Persistence.Enabled = false;

            // RecordException reports a crash without its message; the process-wide event would report it with it.
            options.Errors.CaptureUnhandledExceptions = false;

            options.Traces.Sources.Clear();
            options.Traces.Sources.Add(SourceName);
            options.Metrics.Meters.Clear();
            options.Metrics.Meters.Add(SourceName);
            // Each run reports its own counts, which the backend adds up: the runs share one resource and overlap.
            options.Metrics.Temporality = BelemetryMetricTemporality.Delta;

            options.AddProcessor(allowList);
            options.AddProcessor(sampler);

            if (configure is not null)
            {
                configure(options);
            }
            else
            {
                if (decision.Logs)
                {
                    options.AddExporter(new JsonLinesExporter(logWriter));
                }

                if (endpoints.ConnectionString is { } connectionString)
                {
                    options.AddAzureMonitorExporter(connectionString, azure => azure.Compression = BelemetryCompression.Gzip);
                }

                if (endpoints.OtlpEndpoint is { } endpoint)
                {
                    // Not gzipped: the Aspire dashboard answers a gzipped OTLP/HTTP request with 500 (microsoft/aspire#22824).
                    options.AddOtlpExporter(otlp =>
                    {
                        otlp.Endpoint = endpoint;
                        otlp.Protocol = BelemetryOtlpProtocol.HttpProtobuf;
                    });
                }
            }
        });

        if (endpoints.Handler is { } handler)
        {
            collection.AddSingleton(new BelemetryHttpMessageHandlerProvider(handler));
        }

        var services = collection.BuildServiceProvider();

        // Belemetry starts listening once its logger provider is made, which a host does as it starts.
        _ = services.GetServices<ILoggerProvider>().ToList();

        var telemetry = new CliTelemetry(decision, services, sampler, allowList, longRunning || environment.IsCI);
        var installId = settings.InstallId;

        telemetry.Root = Source.StartActivity($"bit {command}", ActivityKind.Server);
        telemetry.Root?
            .SetTag(TelemetryFields.Command, command)
            .SetTag(TelemetryFields.CliVersion, BuildInfo.Version)
            .SetTag(TelemetryFields.UpdatedFrom, environment.GetVariable(SelfUpdate.HandedOffVariable))
            .SetTag(TelemetryFields.FirstRun, settings.IsFirstRun)
            .SetTag(TelemetryFields.UserId, installId)
            .SetTag(TelemetryFields.SessionId, Guid.NewGuid().ToString("N"))
            .SetTag(TelemetryFields.OsType, environment.Os.ToString().ToLowerInvariant())
            .SetTag(TelemetryFields.OsVersion, Environment.OSVersion.Version.ToString())
            .SetTag(TelemetryFields.Architecture, environment.Architecture.ToString().ToLowerInvariant())
            .SetTag(TelemetryFields.RuntimeVersion, Environment.Version.ToString())
            .SetTag(TelemetryFields.InstallMethod, InstallMethod())
            .SetTag(TelemetryFields.Ci, environment.CiName ?? "none")
            .SetTag(TelemetryFields.Interactive, environment.IsInputRedirected is false && environment.IsOutputRedirected is false && environment.IsCI is false)
            .SetTag(TelemetryFields.Terminal, environment.Terminal)
            .SetTag(TelemetryFields.CodingAgent, environment.CodingAgent ?? "none");

        telemetry.commandTags = new TagList
        {
            { TelemetryFields.Command, command },
            { TelemetryFields.FirstRun, settings.IsFirstRun },
            { TelemetryFields.OsType, environment.Os.ToString().ToLowerInvariant() },
            { TelemetryFields.Ci, environment.CiName ?? "none" },
            { TelemetryFields.CodingAgent, environment.CodingAgent ?? "none" }
        };

        return telemetry;
    }

    public void SetTag(string name, object? value)
    {
        Root?.SetTag(name, value);
    }

    /// <summary>Names the project <paramref name="folder"/> belongs to by the id in its bit.json, if it has one, at every level.</summary>
    public void SetProject(string folder)
    {
        if (Root is not null && Directory.Exists(folder) && Licensing.BitJsonFile.Find(folder)?.ProjectId is { } projectId)
        {
            Root.SetTag(TelemetryFields.ProjectId, projectId.ToString("D"));
        }
    }

    public Activity? StartStep(string step)
    {
        return Source.StartActivity(step, ActivityKind.Internal)?.SetTag(TelemetryFields.Step, step);
    }

    /// <summary>
    /// Ends <paramref name="activity"/> and counts it. Its span is held until the run ends, when <see cref="RunSampler"/>
    /// knows whether the run failed and so whether its trace is kept: the span keeps the end time it has now, and the
    /// next step starts beside it rather than under it.
    /// </summary>
    public void CompleteStep(Activity? activity, StepStatus status, IReadOnlyList<string>? codes = null, string? resultCode = null)
    {
        if (activity is null)
            return;

        activity.SetTag(TelemetryFields.StepOutcome, status.ToString().ToLowerInvariant());

        if (codes is { Count: > 0 })
        {
            activity.SetTag(TelemetryFields.ErrorCode, string.Join(',', codes));
        }

        if (resultCode is not null)
        {
            activity.SetTag(TelemetryFields.ResultCode, resultCode);
        }

        if (status is StepStatus.Failed)
        {
            activity.SetStatus(ActivityStatusCode.Error);
            stepFailed = true;
        }

        var step = activity.GetTagItem(TelemetryFields.Step) as string ?? activity.DisplayName;

        // A tick at least: Activity.Stop sets the end time again when the duration is zero.
        activity.SetEndTime(new DateTime(Math.Max(DateTime.UtcNow.Ticks, activity.StartTimeUtc.Ticks + 1), DateTimeKind.Utc));

        if (Activity.Current == activity)
        {
            Activity.Current = activity.Parent;
        }

        lock (endedSteps)
        {
            endedSteps.Add(activity);
        }

        stepDuration.Record(activity.Duration.TotalSeconds, new TagList
        {
            { TelemetryFields.Step, step },
            { TelemetryFields.StepOutcome, status.ToString().ToLowerInvariant() }
        });
    }

    /// <summary>
    /// Sends what a run at <see cref="TelemetryLevel.Errors"/> does, from now on: its error report if it fails, nothing
    /// else. For <c>bit telemetry off</c>, whose own run would otherwise be reported as one at all.
    /// </summary>
    public void SendErrorsOnly()
    {
        sampler?.ErrorsOnly = true;
        allowList?.Level = TelemetryLevel.Errors;
    }

    public void RecordException(Activity? activity, Exception exception)
    {
        activity ??= Root;

        if (activity is null)
            return;

        var problemId = ProblemId(exception);

        activity.SetStatus(ActivityStatusCode.Error);
        activity.SetTag(TelemetryFields.ProblemId, problemId);
        activity.AddException(exception, new TagList
        {
            { TelemetryFields.ExceptionMessage, $"HResult 0x{exception.HResult:X8}" },
            { TelemetryFields.ExceptionStackTrace, StackWithoutMessages(exception) },
            { TelemetryFields.ProblemId, problemId }
        });
    }

    /// <summary>
    /// Leaves the report to the bit that ran the command instead, which names this one. Kept is what only this one knows:
    /// a step it ran, what went wrong in it, and this computer's first run.
    /// </summary>
    public void HandedOver()
    {
        lock (endedSteps)
        {
            completed = endedSteps.Count is 0 && Root?.Status is not ActivityStatusCode.Error && Root?.GetTagItem(TelemetryFields.FirstRun) is not true;
        }
    }

    /// <summary>
    /// Ends the run: decides whether its trace is kept (See <see cref="RunSampler"/>), ends its spans, and waits for what
    /// it reports to leave, for <see cref="FlushCap"/> at most, or <see cref="LongFlushCap"/> for a long-running command,
    /// a run in CI and a run that failed. What hasn't left by then is dropped: nothing is kept on disk for later.
    /// </summary>
    public async Task CompleteAsync(int exitCode)
    {
        if (completed)
            return;

        completed = true;
        var failed = exitCode != 0 || stepFailed;

        if (Root is not null)
        {
            var tags = commandTags;
            tags.Add(TelemetryFields.CommandOutcome, OutcomeOf(exitCode));

            if (Root.GetTagItem(TelemetryFields.UsageError) is string usageError)
            {
                tags.Add(TelemetryFields.UsageError, usageError);
            }

            commandDuration.Record(stopwatch.Elapsed.TotalSeconds, tags);

            Root.SetTag(TelemetryFields.ExitCode, exitCode);

            if (exitCode != 0)
            {
                Root.SetStatus(ActivityStatusCode.Error);
            }

            sampler?.Failed = failed || Root.Status is ActivityStatusCode.Error;

            lock (endedSteps)
            {
                foreach (var step in endedSteps)
                {
                    step.Stop();
                }

                endedSteps.Clear();
            }

            Root.Dispose();
        }

        if (services is null)
            return;

        var cap = longFlush || failed ? LongFlushCap : FlushCap;

        // A little past the cap: once flushed, Belemetry's own end has nothing left to send.
        await Task.WhenAny(ShutdownAsync(services, cap), Task.Delay(cap + TimeSpan.FromMilliseconds(200)));
    }

    private static async Task ShutdownAsync(ServiceProvider services, TimeSpan cap)
    {
        try
        {
            using (var timeout = new CancellationTokenSource(cap))
            {
                await using var scope = services.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<IBelemetry>().FlushAsync(timeout.Token);
            }
        }
        catch (Exception)
        {
        }

        try
        {
            // Flushes again, with nothing left to send, and stops listening.
            await services.DisposeAsync();
        }
        catch (Exception)
        {
        }
    }

    /// <summary>How a run ended, by its exit code (See the README's Exit codes).</summary>
    public static string OutcomeOf(int exitCode) => exitCode switch
    {
        CliApp.ExitOk => "succeeded",
        CliApp.ExitUsage => "wrong_usage",
        CliApp.ExitCheckFailed => "check_failed",
        130 => "canceled",
        _ => "failed"
    };

    public static string StackWithoutMessages(Exception exception)
    {
        var builder = new StringBuilder();

        for (var current = exception; current is not null; current = current.InnerException)
        {
            builder.Append(builder.Length == 0 ? "" : "---> ").AppendLine(current.GetType().FullName);

            if (current.StackTrace is { } stackTrace)
            {
                builder.AppendLine(stackTrace);
            }
        }

        return builder.ToString();
    }

    public static string ProblemId(Exception exception)
    {
        var frames = new StackTrace(exception, false).GetFrames();
        var frame = frames.FirstOrDefault(f => f.GetMethod()?.DeclaringType?.FullName?.StartsWith("Bit.", StringComparison.Ordinal) is true)
            ?? frames.FirstOrDefault();
        var method = frame?.GetMethod();

        return method is null
            ? exception.GetType().FullName ?? "unknown"
            : $"{exception.GetType().FullName} at {method.DeclaringType?.FullName}.{method.Name}";
    }

    public static string InstallMethod() => InstallMethod(AppContext.BaseDirectory);

    public static string InstallMethod(string baseDirectory)
    {
        var directory = baseDirectory.Replace('\\', '/');

        if (directory.Contains("/.dotnet/tools/.store/", StringComparison.OrdinalIgnoreCase) || directory.Contains("/.bitplatform/cli/", StringComparison.OrdinalIgnoreCase))
            return "tool";

        if (directory.Contains("/.store/", StringComparison.OrdinalIgnoreCase))
            return "tool-path";

        if (directory.Contains("/.nuget/packages/", StringComparison.OrdinalIgnoreCase) || directory.Contains("dnx", StringComparison.OrdinalIgnoreCase))
            return "dnx";

        return "local";
    }
}
