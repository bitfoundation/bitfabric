using System.Text.Json;
using Bit.Belemetry;

namespace Bit.Cli.Telemetry;

/// <summary>
/// <c>BIT_CLI_TELEMETRY=log</c>: each span and each metric point a line on stderr, exactly as the fields leave for the
/// real endpoints, which get them too.
/// </summary>
public sealed class JsonLinesExporter(TextWriter writer) : IBelemetryExporter
{
    public string Name => "log";

    public ValueTask<BelemetryExportResult> ExportAsync(BelemetryBatch batch, CancellationToken cancellationToken)
    {
        foreach (var span in batch.Spans)
        {
            Write(new Dictionary<string, object?>
            {
                ["name"] = span.Name,
                ["kind"] = span.Kind.ToString(),
                ["traceId"] = span.TraceId,
                ["spanId"] = span.SpanId,
                ["parentSpanId"] = span.ParentSpanId,
                ["durationMs"] = Math.Round(span.Duration.TotalMilliseconds),
                ["status"] = span.Status.ToString(),
                ["samplingRatio"] = span.SamplingRatio,
                ["tags"] = Tags(span.Attributes),
                ["events"] = span.Events.Select(e => new Dictionary<string, object?> { ["name"] = e.Name, ["tags"] = Tags(e.Attributes) }).ToArray()
            });
        }

        foreach (var metric in batch.Metrics)
        {
            foreach (var point in metric.Points.Where(p => p.HasDeltaUpdate))
            {
                Write(new Dictionary<string, object?>
                {
                    ["metric"] = metric.Name,
                    ["unit"] = metric.Unit,
                    ["tags"] = Tags(point.Attributes),
                    ["value"] = metric.Type is BelemetryMetricType.Histogram
                        ? new Dictionary<string, object> { ["count"] = point.DeltaCount, ["sum"] = point.DeltaSum }
                        : point.IsInteger ? point.DeltaLongValue : point.DeltaValue
                });
            }
        }

        return ValueTask.FromResult(BelemetryExportResult.Success);
    }

    private static Dictionary<string, string?> Tags(BelemetryAttributes attributes) => attributes.ToDictionary(a => a.Key, a => (string?)BelemetryAttributes.ToInvariantString(a.Value));

    private void Write(Dictionary<string, object?> item)
    {
        var line = "telemetry " + JsonSerializer.Serialize(item);

        lock (writer)
        {
            writer.WriteLine(line);
        }
    }
}
