using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace Bit.Fabric.Tests.Features.Growth;

/// <summary>
/// The measurements of the app's own meter, recorded while a test runs. The server runs in the tests' process, and the tests
/// run in parallel, so it holds other tests' measurements too: assert what has to be there, or what may never be, never a
/// total.
/// </summary>
public sealed class MetricRecorder : IDisposable
{
    private readonly MeterListener listener = new();
    private readonly ConcurrentQueue<(string Instrument, Dictionary<string, object?> Tags)> measurements = new();

    public MetricRecorder(params string[] instruments)
    {
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == Meter.Current.Name && instruments.Contains(instrument.Name))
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

    /// <summary>Whether <paramref name="instrument"/> was measured with all of <paramref name="tags"/>.</summary>
    public bool Has(string instrument, params (string Name, object? Value)[] tags)
        => Of(instrument).Any(measurement => tags.All(tag => measurement.TryGetValue(tag.Name, out var value) && Equals(value, tag.Value)));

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
