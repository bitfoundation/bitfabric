using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Text;
using Azure.Monitor.OpenTelemetry.Exporter;
using Bit.Cli.Infrastructure;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Bit.Cli.Telemetry;

public sealed class CliTelemetry : IDisposable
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

    private readonly OpenTelemetrySdk? sdk;
    private readonly Stopwatch stopwatch = Stopwatch.StartNew();
    private TagList commandTags;
    private bool completed;

    private CliTelemetry(TelemetryDecision decision, OpenTelemetrySdk? sdk)
    {
        Decision = decision;
        this.sdk = sdk;
    }

    public TelemetryDecision Decision { get; }

    public Activity? Root { get; private set; }

    public string? ErrorId => Root?.TraceId.ToHexString();

    public static CliTelemetry Disabled(TelemetryDecision decision) => new(decision, null);

    /// <param name="configure">A test's own exporter of the spans, in place of Azure Monitor or the log.</param>
    /// <param name="configureMetrics">A test's own exporter of the metrics. With <paramref name="configure"/> alone, no metric leaves.</param>
    public static CliTelemetry Start(TelemetryDecision decision, CliEnvironment environment, CliSettings settings, string command, bool longRunning, TextWriter logWriter,
        Action<TracerProviderBuilder>? configure = null, Action<MeterProviderBuilder>? configureMetrics = null)
    {
        if (decision.IsActive is false && configure is null && configureMetrics is null)
            return Disabled(decision);

        PrepareProcess(environment, longRunning);

        var sdk = OpenTelemetrySdk.Create(builder => builder
            .ConfigureResource(resource => resource.Clear().AddService("bit", serviceVersion: BuildInfo.Version, serviceInstanceId: "cli"))
            .WithTracing(tracing =>
            {
                tracing.AddSource(SourceName).AddProcessor(new AllowListProcessor(decision.Level));

                if (configure is not null)
                {
                    configure(tracing);
                }
                else if (decision.LogOnly)
                {
                    tracing.SetSampler(new AlwaysOnSampler()).AddProcessor(new SimpleActivityExportProcessor(new JsonLinesExporter(logWriter)));
                }
                else
                {
                    tracing.AddAzureMonitorTraceExporter(options =>
                    {
                        options.ConnectionString = BuildInfo.TelemetryConnectionString;
                        options.StorageDirectory = Path.Combine(environment.BitDirectory, "telemetry");
                        options.TracesPerSecond = null;
                        options.SamplingRatio = 1F;
                        options.EnableLiveMetrics = false;
                        options.EnableStandardMetrics = false;
                        options.EnablePerformanceCounters = false;
                    });
                }
            })
            .WithMetrics(metrics =>
            {
                metrics.AddMeter(SourceName);

                if (configure is not null || configureMetrics is not null)
                {
                    configureMetrics?.Invoke(metrics);
                }
                else if (decision.LogOnly)
                {
                    // Collected once, when the run ends: a run is one export.
                    metrics.AddReader(new BaseExportingMetricReader(new JsonLinesMetricExporter(logWriter)));
                }
                else
                {
                    metrics.AddAzureMonitorMetricExporter(options =>
                    {
                        options.ConnectionString = BuildInfo.TelemetryConnectionString;
                        options.StorageDirectory = Path.Combine(environment.BitDirectory, "telemetry");
                        options.EnableLiveMetrics = false;
                        options.EnableStandardMetrics = false;
                        options.EnablePerformanceCounters = false;
                    });
                }
            }));

        var telemetry = new CliTelemetry(decision, sdk);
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

    public Activity? StartStep(string step)
    {
        return Source.StartActivity(step, ActivityKind.Internal)?.SetTag(TelemetryFields.Step, step);
    }

    public static void CompleteStep(Activity? activity, StepStatus status, IReadOnlyList<string>? codes = null, string? resultCode = null)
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
        }

        var step = activity.GetTagItem(TelemetryFields.Step) as string ?? activity.DisplayName;

        activity.Dispose();

        stepDuration.Record(activity.Duration.TotalSeconds, new TagList
        {
            { TelemetryFields.Step, step },
            { TelemetryFields.StepOutcome, status.ToString().ToLowerInvariant() }
        });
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

    public void Complete(int exitCode)
    {
        if (completed)
            return;

        completed = true;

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

            Root.Dispose();
        }

        try
        {
            sdk?.Dispose();
        }
        catch (Exception)
        {
        }
    }

    public void Dispose() => Complete(0);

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

    private static void PrepareProcess(CliEnvironment environment, bool longRunning)
    {
        AppContext.SetData("Azure.Monitor.OpenTelemetry.Exporter.ShutdownDrainBudgetMilliseconds", longRunning || environment.IsCI ? 2000 : 0);

        if (environment.IsCI)
        {
            AppContext.SetSwitch("Azure.Monitor.OpenTelemetry.Exporter.DisablePersistOnShutdown", true);
        }

        Environment.SetEnvironmentVariable("APPLICATIONINSIGHTS_STATSBEAT_DISABLED", "true");

        foreach (var variable in CliEnvironment.InProcessOnlyVariables.Where(v => v is not "APPLICATIONINSIGHTS_STATSBEAT_DISABLED"))
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }
}
