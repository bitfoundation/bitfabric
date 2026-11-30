namespace Boilerplate.Shared.Features.Diagnostic;

/// <summary>
/// Where bit Fabric (https://bitfabric.co) reads this app. One prefix, which is also the OAuth resource (RFC 8707) its
/// token is for, so one approval of the <c>bitfabric</c> scope covers every address under it, those added later included.
/// Each address carries its version: a change that would break what bit Fabric reads comes as <c>v2</c> next to <c>v1</c>.
/// The anonymous <c>/health</c> and <c>/alive</c> stay where they are and say one word.
/// </summary>
public static class BitFabricPaths
{
    public const string Prefix = "/bitfabric";

    /// <summary>The detailed health report (See <see cref="HealthReportDto"/>).</summary>
    public const string HealthV1 = $"{Prefix}/v1/health";

    /// <summary>What is on and off in this deployment, never a secret (See <see cref="BitFabricSettingsDto"/>).</summary>
    public const string SettingsV1 = $"{Prefix}/v1/settings";

    /// <summary>What the API reference groups them under.</summary>
    public const string Tag = "bit Fabric";
}
