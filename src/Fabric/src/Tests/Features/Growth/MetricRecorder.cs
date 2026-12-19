using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Bit.Fabric.LandingPage.Client.Infrastructure.Services;

namespace Bit.Fabric.Tests.Features.Growth;

/// <summary>
/// The measurements of the app's own meter and the landing page's, recorded while a test runs. Each meter is one for the whole
/// process, which every test's server runs in, so a test that records is [DoNotParallelize]: MSTest runs those after the others, one at a time,
/// and what the recorder holds is that test's own.
/// </summary>
public sealed class MetricRecorder : IDisposable
{
    private readonly MeterListener listener = new();
    private readonly ConcurrentQueue<(string Instrument, Dictionary<string, object?> Tags)> measurements = new();

    public MetricRecorder(params string[] instruments)
    {
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if ((instrument.Meter.Name == Meter.Current.Name || instrument.Meter.Name == LandingMetrics.MeterName) && instruments.Contains(instrument.Name))
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) => Add(instrument, tags));
        listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) => Add(instrument, tags));
        listener.Start();
    }

    /// <summary>The tags of each measurement of <paramref name="instrument"/>.</summary>
    public IReadOnlyList<Dictionary<string, object?>> Of(string instrument) => [.. measurements.Where(m => m.Instrument == instrument).Select(m => m.Tags)];

    /// <summary>How many times <paramref name="instrument"/> was measured with all of <paramref name="tags"/>.</summary>
    public int Count(string instrument, params (string Name, object? Value)[] tags)
        => Of(instrument).Count(measurement => tags.All(tag => measurement.TryGetValue(tag.Name, out var value) && Equals(value, tag.Value)));

    /// <summary>Every tag of every measurement, as text.</summary>
    public IEnumerable<string> AllTags => measurements.SelectMany(m => m.Tags.Select(tag => $"{m.Instrument} {tag.Key}={tag.Value}"));

    public void Dispose() => listener.Dispose();

    private void Add(Instrument instrument, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var copy = new Dictionary<string, object?>();

        foreach (var tag in tags)
        {
            copy[tag.Key] = tag.Value;
        }

        measurements.Enqueue((instrument.Name, copy));
    }
}
