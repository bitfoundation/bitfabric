//+:cnd:noEmit
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Boilerplate.Shared.Features.Diagnostic;

namespace Boilerplate.Server.Shared.Infrastructure.Services;

/// <summary>
/// The part of <see cref="DeploymentConfigurationDto"/> both server projects have. A standalone api and Server.Web are
/// two processes with two configurations, so each of them answers for itself.
/// </summary>
public static class DeploymentConfigurationReader
{
    public static DeploymentConfigurationDto ReadShared(IConfiguration configuration, ServerSharedSettings settings, IHostEnvironment environment, Assembly assembly)
    {
        var rendering = configuration.GetSection("WebAppRender");

        return new()
        {
            InstanceName = System.Environment.MachineName,
            Environment = environment.EnvironmentName,
            ApplicationVersion = assembly.GetName().Version?.ToString(3),
            TimeZone = TimeZoneInfo.Local.Id,
            Runtime = RuntimeInformation.FrameworkDescription,
            OperatingSystem = $"{RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})",
            ProcessorCount = System.Environment.ProcessorCount,
            // Not the machine's memory: in a container this is the cgroup limit the process is killed for crossing.
            AvailableMemoryBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
            UsedMemoryBytes = System.Environment.WorkingSet,
            Uptime = DateTimeOffset.UtcNow - Process.GetCurrentProcess().StartTime.ToUniversalTime(),
            SupportedCultures = CultureInfoManager.InvariantGlobalization
                ? []
                : [.. CultureInfoManager.SupportedCultures.Select(culture => culture.Culture.Name)],
            TrustedOrigins = settings.TrustedOrigins,
            TrustedOriginsRegex = settings.TrustedOriginsRegex().ToString(),
            ForwardedHeadersConfigured = configuration.GetSection("ForwardedHeaders").Exists(),

            OutputCachingEnabled = settings.ResponseCaching?.EnableOutputCaching is true,
            CdnEdgeCachingEnabled = settings.ResponseCaching?.EnableCdnEdgeCaching is true,

            // Null in a standalone api, which renders nothing; Server.Web answers for it there.
            BlazorMode = rendering.Exists() ? rendering["BlazorMode"] : null,
            PrerenderEnabled = rendering.GetValue<bool>("PrerenderEnabled"),

            //#if (sentry == true)
            SentryConfigured = string.IsNullOrWhiteSpace(configuration["Sentry:Dsn"]) is false,
            //#endif
            //#if (appInsights == true)
            AzureMonitorConfigured = string.IsNullOrWhiteSpace(configuration["ApplicationInsights:ConnectionString"]) is false,
            //#endif
            OtlpExporterConfigured = string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]) is false
                                     || string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_LOGS_ENDPOINT"]) is false
        };
    }

    /// <summary>
    /// Where Bswup's service worker reads its asset list: Client.Web's <c>ServiceWorkerAssetsManifest</c> at the root
    /// of the front end, which is also Bswup's default.
    /// </summary>
    public const string ServiceWorkerAssetsUrl = "/service-worker-assets.js";

    private static readonly string[] blazorModes = ["BlazorAuto", "BlazorServer", "BlazorWebAssembly", "BlazorSsr"];

    /// <summary>
    /// <see cref="MonitorSettingsDto"/>, what <c>/healthz/settings/v1</c> answers. Read from the configuration this
    /// process runs with, so in a standalone deployment the api and Server.Web each answer for themselves.
    /// </summary>
    public static MonitorSettingsDto ReadMonitorSettings(IConfiguration configuration, ServerSharedSettings settings)
    {
        // Only a process that renders pages has the section; a standalone api doesn't (See WebAppRenderOptions).
        var rendering = configuration.GetSection("WebAppRender");
        var renders = rendering.Exists();

        // As WebAppRenderOptions binds it: an unset mode is the enum's first, BlazorAuto.
        var blazorMode = renders ? blazorModes.FirstOrDefault(mode => string.Equals(mode, rendering["BlazorMode"], StringComparison.OrdinalIgnoreCase)) ?? blazorModes[0] : null;

        return new()
        {
            BlazorMode = blazorMode,
            // Static server rendering sends every page rendered, whatever PrerenderEnabled says.
            PrerenderEnabled = renders ? blazorMode is "BlazorSsr" || rendering.GetValue<bool>("PrerenderEnabled") : null,
            OutputCachingEnabled = settings.ResponseCaching?.EnableOutputCaching is true,
            CdnEdgeCachingEnabled = settings.ResponseCaching?.EnableCdnEdgeCaching is true,
            // CloudflareOptions.Configured, read here as keys: the purge lives in Server.Api, which this project can't reference.
            CloudflareCachePurgeConfigured = string.IsNullOrWhiteSpace(configuration["Cloudflare:ApiToken"]) is false
                                             && configuration.GetSection("Cloudflare:ZoneIds").Get<string[]>() is { Length: > 0 },
            ServiceWorkerAssetsUrl = renders ? ServiceWorkerAssetsUrl : null
        };
    }
}
