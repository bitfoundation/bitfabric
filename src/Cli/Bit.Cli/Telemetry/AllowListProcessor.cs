using Bit.Belemetry;

namespace Bit.Cli.Telemetry;

/// <summary>
/// Takes off a span every field that isn't on <see cref="TelemetryFields"/>' list, and the usage fields below
/// <see cref="TelemetryLevel.All"/>, so nothing else leaves the machine whatever the code set on it.
/// </summary>
public sealed class AllowListProcessor(TelemetryLevel level) : IBelemetryProcessor
{
    public TelemetryLevel Level { get; set; } = level;

    public bool OnSpan(BelemetrySpan span)
    {
        span.Attributes.RemoveWhere((key, _) => TelemetryFields.IsAllowed(key) is false || (Level is not TelemetryLevel.All && TelemetryFields.IsUsage(key)));
        return true;
    }
}
