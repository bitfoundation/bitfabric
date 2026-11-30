using System.Text.Json;
using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace Bit.Cli.Telemetry;

/// <summary>The metrics' counterpart of <see cref="JsonLinesExporter"/>: each point a line on stderr, sent nowhere.</summary>
public sealed class JsonLinesMetricExporter(TextWriter writer) : BaseExporter<Metric>
{
    public override ExportResult Export(in Batch<Metric> batch)
    {
        foreach (var metric in batch)
        {
            foreach (ref readonly var point in metric.GetMetricPoints())
            {
                var tags = new Dictionary<string, string?>();

                foreach (var tag in point.Tags)
                {
                    tags[tag.Key] = tag.Value?.ToString();
                }

                object? value = metric.MetricType switch
                {
                    MetricType.Histogram => new Dictionary<string, object> { ["count"] = point.GetHistogramCount(), ["sum"] = point.GetHistogramSum() },
                    MetricType.LongSum or MetricType.LongSumNonMonotonic => point.GetSumLong(),
                    MetricType.DoubleSum or MetricType.DoubleSumNonMonotonic => point.GetSumDouble(),
                    MetricType.LongGauge => point.GetGaugeLastValueLong(),
                    MetricType.DoubleGauge => point.GetGaugeLastValueDouble(),
                    _ => null
                };

                var item = new Dictionary<string, object?>
                {
                    ["metric"] = metric.Name,
                    ["unit"] = metric.Unit,
                    ["tags"] = tags,
                    ["value"] = value
                };

                lock (writer)
                {
                    writer.WriteLine("telemetry " + JsonSerializer.Serialize(item));
                }
            }
        }

        return ExportResult.Success;
    }
}
