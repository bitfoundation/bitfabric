using System.Reflection;

namespace Bit.Cli.Infrastructure;

public static class BuildInfo
{
    public const string RepositoryUrl = "https://github.com/bitfoundation/bitfabric";

    public const string PackageId = "Bit.Cli";

    private static readonly Assembly assembly = typeof(BuildInfo).Assembly;

    private static readonly string informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";

    public static string Version { get; } = Metadata("BitCliVersion") ?? informationalVersion.Split('+')[0];

    public static string? Commit { get; } = informationalVersion.Split('+') is [_, var commit, ..] && commit.Length >= 7 ? commit : null;

    public static string? ShortCommit => Commit?[..7];

    public static string? RunUrl { get; } = Metadata("BitCliBuildRunUrl");

    /// <summary>Application Insights, where an official build sends its telemetry (See the README's Telemetry).</summary>
    public static string? TelemetryConnectionString { get; } = Metadata("BitCliTelemetryConnectionString");

    /// <summary>
    /// bit Fabric's own OTLP/HTTP endpoint, where an official build also sends its telemetry: <c>/v1/traces</c> and
    /// <c>/v1/metrics</c> under it reach bit Fabric Production's Aspire dashboard.
    /// </summary>
    public static Uri? TelemetryOtlpEndpoint { get; } = Uri.TryCreate(Metadata("BitCliTelemetryOtlpEndpoint"), UriKind.Absolute, out var endpoint) && endpoint.Scheme is "https" or "http" ? endpoint : null;

    /// <summary>Whether this build has anywhere to send telemetry; a local build has nowhere.</summary>
    public static bool CanSendTelemetry => TelemetryConnectionString is not null || TelemetryOtlpEndpoint is not null;

    public static bool IsOfficialBuild => RunUrl is not null;

    public static string SourceUrl => $"{RepositoryUrl}/tree/{Commit?[..12] ?? "main"}/src/Cli";

    public static string PackageUrl => $"https://www.nuget.org/packages/{PackageId}/{Version}";

    private static string? Metadata(string key)
    {
        var value = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}
