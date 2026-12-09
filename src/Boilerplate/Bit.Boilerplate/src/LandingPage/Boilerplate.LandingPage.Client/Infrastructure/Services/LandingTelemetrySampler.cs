//-:cnd:noEmit
using System.Collections.Frozen;
using System.Text.RegularExpressions;
using Bit.Belemetry;

namespace Boilerplate.LandingPage.Client.Infrastructure.Services;

// [mirror] the apps' sampling - keep in sync with:
// - src/Shared/Infrastructure/Services/AppBelemetryProcessor.cs (the landing page has no background jobs and no known exceptions)
/// <summary>
/// Thins out what the landing page's server and browser export, the way the app's AppBelemetryProcessor does: every error
/// and every span slower than a second is kept, and of the rest only <see cref="SamplingRatio"/>, decided on the trace id.
/// </summary>
public sealed partial class LandingTelemetrySampler : IBelemetryProcessor
{
    public const double SamplingRatio = 0.05;

    /// <summary>Development, where every record is wanted for debugging.</summary>
    public static readonly bool ExportEverything =
#if Development
        true;
#else
        false;
#endif

    public bool OnSpan(BelemetrySpan span)
    {
        if (span.Attributes.Any(attribute => attribute.Value is string value && HealthCheckPath().IsMatch(value)))
            return false;

        if (ExportEverything || span.Status is BelemetryStatusCode.Error || span.Duration > TimeSpan.FromSeconds(1)) return true;

        // A browser's span the server relays was sampled where it was recorded (See Browser.RecordSampleRatio).
        if (span.SamplingRatio <= SamplingRatio) return true;

        if (BelemetrySampler.ShouldSample(span.TraceId, SamplingRatio) is false)
            return false;

        span.SamplingRatio = Math.Min(span.SamplingRatio, SamplingRatio);

        return true;
    }

    public bool OnLog(BelemetryLogRecord log)
    {
        if (ExportEverything || string.IsNullOrEmpty(log.EventName) is false || log.Severity >= BelemetrySeverity.Error) return true;

        if (log.SamplingRatio <= SamplingRatio) return true;

        var traceId = log.TraceId is { } id && id.Any(c => c is not '0') ? id : null;
        if ((traceId is not null ? BelemetrySampler.ShouldSample(traceId, SamplingRatio) : Random.Shared.NextDouble() < SamplingRatio) is false)
            return false;

        log.SamplingRatio = traceId is not null ? Math.Min(log.SamplingRatio, SamplingRatio) : log.SamplingRatio * SamplingRatio;

        return true;
    }

    public bool OnMetric(BelemetryMetric metric)
    {
        return ExportEverything || (DroppedMetrics.Contains(metric.Name) is false
            && DroppedMetricPrefixes.Any(prefix => metric.Name.StartsWith(prefix, StringComparison.Ordinal)) is false);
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

    [GeneratedRegex(@"/(alive|health)(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HealthCheckPath();
}
