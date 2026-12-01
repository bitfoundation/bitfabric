using Bit.Cli.Infrastructure;

namespace Bit.Cli.Telemetry;

/// <summary>Where a run's telemetry goes: Application Insights and bit Fabric's OTLP/HTTP endpoint.</summary>
/// <param name="Handler">What sends the requests: the platform's own when null, a test's to see them.</param>
public sealed record TelemetryEndpoints(string? ConnectionString, Uri? OtlpEndpoint, HttpMessageHandler? Handler = null)
{
    public static TelemetryEndpoints OfThisBuild { get; } = new(BuildInfo.TelemetryConnectionString, BuildInfo.TelemetryOtlpEndpoint);
}
