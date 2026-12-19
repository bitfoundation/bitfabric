// [mirror] the apps' sampling - keep in sync with:
// - src/LandingPage/Bit.Fabric.LandingPage.Client/Infrastructure/Services/LandingTelemetrySampler.cs
using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Bit.Belemetry;

namespace Bit.Fabric.Shared.Infrastructure.Services;

/// <summary>
/// Thins out what Belemetry exports, the same way on the servers and on the clients (WebAssembly, Windows, Android and
/// iOS): every unexpected error and every span slower than a second is kept, a background job only when it fails, and of
/// the rest only <see cref="SamplingRatio"/> - whole traces, decided on the trace id, so a kept request keeps its client and server
/// spans together. What is kept carries the ratio it was kept at, so OTLP backends and Application Insights count each
/// kept item for the ones dropped. Metrics are not sampled, but the ones <see cref="OnMetric"/> names are dropped.
/// </summary>
/// <param name="exportEverything">Development, where every record is wanted for debugging.</param>
/// <param name="sampleLogs">
/// Whether this processor samples the logs too. The servers sample theirs before any logger provider sees them
/// (<c>AppLoggingSampler</c>), so only the clients' registration turns this on: sampling a log twice would keep the
/// square of the ratio, and the clients' in-app log viewers keep every entry.
/// </param>
public partial class AppBelemetryProcessor(bool exportEverything, bool sampleLogs) : IBelemetryProcessor
{
    public const double SamplingRatio = 0.05;

    /// <summary>A measurement tagged with it is never exported.</summary>
    public const string NotExportedAttribute = "app.not_exported";

    public bool OnSpan(BelemetrySpan span)
    {
        if (IsHealthCheck(span))
            return false;

        if (exportEverything) return true;

        // Processes spans at their completion boundary (tail-based sampling).
        // This method ensures that critical or unexpected application failures are 100% recorded,
        // while successfully completed spans and expected known/transient errors
        // are down-sampled to a 5% execution rate to optimize telemetry storage/costs.

        // Check if the span failed (status is Error)
        bool isFailed = span.Status == BelemetryStatusCode.Error;

        // A background job taking minutes is its normal pace, and hangfire.job.duration measures every run.
        var wasSlow = span.Duration > TimeSpan.FromSeconds(1) && span.Attributes.GetString("job.type") is null;

        // Apply 5% sampling to all spans except unhandled critical errors and slow spans.
        if ((isFailed is false || IsKnownOrTransient(span.Attributes)) && wasSlow is false)
        {
            // A browser's span the server relays was sampled where it was recorded (See Browser.RecordSampleRatio).
            if (span.SamplingRatio <= SamplingRatio) return true;

            if (BelemetrySampler.ShouldSample(span.TraceId, SamplingRatio) is false)
                return false;

            span.SamplingRatio = Math.Min(span.SamplingRatio, SamplingRatio);
        }

        return true;
    }

    public bool OnLog(BelemetryLogRecord log)
    {
        if (exportEverything || sampleLogs is false) return true;

        // Events - page views, web vitals, custom events - are measurements rather than log lines, and a page's own
        // error is an error: they pass as they are.
        if (string.IsNullOrEmpty(log.EventName) is false) return true;

        // An error or a critical entry is kept, unless it is about a known or transient exception (See ClientExceptionHandlerBase).
        if (log.Severity >= BelemetrySeverity.Error && IsKnownOrTransient(log.Attributes) is false) return true;

        // An entry the browser sampled where it was written.
        if (log.SamplingRatio <= SamplingRatio) return true;

        // The rest at the spans' ratio, decided on the trace id like them when the entry was written within a trace, so a
        // kept trace keeps its logs.
        var traceId = log.TraceId is { } id && id.Any(c => c is not '0') ? id : null;
        var withinTrace = traceId is not null;
        if ((traceId is not null ? BelemetrySampler.ShouldSample(traceId, SamplingRatio) : Random.Shared.NextDouble() < SamplingRatio) is false)
            return false;

        log.SamplingRatio = withinTrace ? Math.Min(log.SamplingRatio, SamplingRatio) : log.SamplingRatio * SamplingRatio;

        return true;
    }

    /// <summary>
    /// Drops the metrics no chart or alert reads, which come out on every export for each route, host, component or heap
    /// generation: a Blazor event handler's duration, whose spans are dropped too, the router's match attempts, the HTTP
    /// client's connection pool, the GC heap's size by generation (the working set and the committed memory stay), and
    /// the counters that help only while watching a problem live, which the Aspire dashboard shows: the JIT, Kestrel's
    /// connections, the requests in flight, SignalR, FusionCache, Hangfire's queues, Belemetry's own exports, and
    /// authentication and authorization (a failed sign-in is logged).
    /// </summary>
    public bool OnMetric(BelemetryMetric metric)
    {
        if (exportEverything) return true;

        if (DroppedMetrics.Contains(metric.Name) || DroppedMetricPrefixes.Any(prefix => metric.Name.StartsWith(prefix, StringComparison.Ordinal)))
            return false;

        // A request bit Fabric's monitoring makes to a customer's app: each round's timings are kept in the database
        // (See MonitoringMetricsHandler).
        if (metric.Points.RemoveAll(point => point.Attributes.Any(attribute => attribute.Key is NotExportedAttribute)) > 0 && metric.Points.Count is 0)
            return false;
        return true;
    }

    private static readonly FrozenSet<string> DroppedMetrics = FrozenSet.Create(StringComparer.Ordinal,
        "aspnetcore.components.handle_event.duration", "aspnetcore.routing.match_attempts",
        "http.client.open_connections", "http.client.connection.duration", "http.client.request.time_in_queue",
        "dotnet.gc.last_collection.heap.size", "dotnet.gc.last_collection.heap.fragmentation.size",
        "dotnet.jit.compiled_methods", "dotnet.jit.compiled_il.size", "dotnet.jit.compilation.time",
        "dotnet.assembly.count", "dotnet.timer.count", "dotnet.process.cpu.count",
        "http.server.active_requests", "http.client.active_requests");

    private static readonly string[] DroppedMetricPrefixes =
        ["kestrel.", "signalr.", "fusioncache.", "belemetry.", "hangfire.jobs.", "aspnetcore.authentication.", "aspnetcore.authorization."];

    /// <summary>
    /// The server's exception handler tags the request's span, and the client's tags the entry it logs (a logging scope,
    /// which Belemetry turns into attributes).
    /// </summary>
    private static bool IsKnownOrTransient(BelemetryAttributes attributes)
    {
        return attributes.GetString("HasKnownException") is "true" || attributes.GetString("HasTransientException") is "true";
    }

    /// <summary>
    /// A health check: a request, a call or an output cache entry (Fusion ASP.NET Core Output Cache, whose keys are upper
    /// case) whose path is /alive or /health, or below one. Only the path is read, so a page like /healthcare, a call to
    /// health.example.com and one carrying ?returnUrl=/health are kept.
    /// </summary>
    private static bool IsHealthCheck(BelemetrySpan span)
    {
        return IsHealthCheckPath(span.Attributes.GetString(BelemetrySemanticConventions.UrlPath))
            || IsHealthCheckPath(span.Attributes.GetString(BelemetrySemanticConventions.HttpRoute))
            || IsHealthCheckPath(span.Attributes.GetString("fusioncache.operation.key"))
            || (Uri.TryCreate(span.Attributes.GetString(BelemetrySemanticConventions.UrlFull), UriKind.Absolute, out var url) && IsHealthCheckPath(url.AbsolutePath));
    }

    private static bool IsHealthCheckPath(string? path) => path is not null && HealthCheckPath().IsMatch(path);

    [GeneratedRegex(@"/(alive|health)(/|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthCheckPath();
}
