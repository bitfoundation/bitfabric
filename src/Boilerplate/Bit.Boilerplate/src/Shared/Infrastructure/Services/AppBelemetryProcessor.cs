using Bit.Belemetry;

namespace Boilerplate.Shared.Infrastructure.Services;

/// <summary>
/// Thins out what Belemetry exports, the same way on the servers and on the clients (WebAssembly, Windows, Android and
/// iOS): every unexpected error and every span slower than a second is kept, and of the rest only
/// <see cref="SamplingRatio"/> - whole traces, decided on the trace id, so a kept request keeps its client and server
/// spans together. What is kept carries the ratio it was kept at, so OTLP backends and Application Insights count each
/// kept item for the ones dropped. Metrics are not sampled.
/// </summary>
/// <param name="exportEverything">Development, where every record is wanted for debugging.</param>
/// <param name="sampleLogs">
/// Whether this processor samples the logs too. The servers sample theirs before any logger provider sees them
/// (<c>AppLoggingSampler</c>), so only the clients' registration turns this on: sampling a log twice would keep the
/// square of the ratio, and the clients' in-app log viewers keep every entry.
/// </param>
public class AppBelemetryProcessor(bool exportEverything, bool sampleLogs) : IBelemetryProcessor
{
    public const double SamplingRatio = 0.05;

    public bool OnSpan(BelemetrySpan span)
    {
        // Prevents health check calls from being exported (Fusion ASP.NET Core Output Cache)
        if (span.Attributes.Any(attribute => attribute.Value is string value && (value.Contains("/ALIVE", StringComparison.Ordinal) || value.Contains("/HEALTH", StringComparison.Ordinal))))
            return false;

        if (exportEverything) return true;

        // Processes spans at their completion boundary (tail-based sampling).
        // This method ensures that critical or unexpected application failures are 100% recorded,
        // while successfully completed spans and expected known/transient errors
        // are down-sampled to a 5% execution rate to optimize telemetry storage/costs.

        // Check if the span failed (status is Error)
        bool isFailed = span.Status == BelemetryStatusCode.Error;

        var wasSlow = span.Duration > TimeSpan.FromSeconds(1);

        // Apply 5% sampling to all spans except unhandled critical errors and slow spans.
        if ((isFailed is false || IsKnownOrTransient(span.Attributes)) && wasSlow is false)
        {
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
    /// The server's exception handler tags the request's span, and the client's tags the entry it logs (a logging scope,
    /// which Belemetry turns into attributes).
    /// </summary>
    private static bool IsKnownOrTransient(BelemetryAttributes attributes)
    {
        return attributes.GetString("HasKnownException") is "true" || attributes.GetString("HasTransientException") is "true";
    }
}
