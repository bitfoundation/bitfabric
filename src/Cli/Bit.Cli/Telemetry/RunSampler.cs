using Bit.Belemetry;

namespace Bit.Cli.Telemetry;

/// <summary>
/// Keeps the whole trace of every run that failed, or had a step fail, and <see cref="Ratio"/> of the runs that went fine,
/// whole too: the same runs in Application Insights and over OTLP, as <see cref="BelemetrySampler"/> decides on the trace
/// id. A kept run that went fine stands for <c>1 / Ratio</c> runs (<see cref="BelemetrySpan.SamplingRatio"/>), so the
/// counts of requests stay true. The metrics are never sampled. <see cref="CliTelemetry"/> holds every span of a run
/// until the run ends (See <see cref="CliTelemetry.CompleteStep"/>), so <see cref="Failed"/> is known by then.
/// </summary>
public sealed class RunSampler(double ratio) : IBelemetryProcessor
{
    public double Ratio { get; } = ratio;

    /// <summary>Whether the run failed or had a step fail: its spans are all kept.</summary>
    public bool Failed { get; set; }

    /// <summary>Nothing of the run leaves, its metrics included: <c>bit telemetry off</c> turned it off during the run.</summary>
    public bool Muted { get; set; }

    public bool OnSpan(BelemetrySpan span)
    {
        if (Muted)
            return false;

        if (Failed || span.Status is BelemetryStatusCode.Error)
            return true;

        if (BelemetrySampler.ShouldSample(span.TraceId, Ratio) is false)
            return false;

        span.SamplingRatio = Math.Min(span.SamplingRatio, Ratio);
        return true;
    }

    /// <summary>
    /// A metric goes only with a point that changed since the last export: the end of a run flushes twice, and Belemetry
    /// would otherwise post the second time a request with no point in it (bitfoundation/bitplatform#15571).
    /// </summary>
    public bool OnMetric(BelemetryMetric metric) => Muted is false && metric.Points.Exists(p => p.HasDeltaUpdate);
}
