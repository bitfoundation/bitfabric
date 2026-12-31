//+:cnd:noEmit
using System.Reflection;
using System.Text.Json;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Bit.Belemetry;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Configuration;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Shared.Infrastructure.Services;

namespace Boilerplate.Server.Shared.Infrastructure.Services;

/// <summary>
/// What both server projects report of the deployment: the part of <see cref="DeploymentConfigurationDto"/> they share,
/// and <see cref="BitFabricSettingsDto"/>. Where the two overlap, they read the same value here. A standalone api and
/// Server.Web are two processes with two configurations, so each of them answers for itself.
/// </summary>
public static class DeploymentConfigurationReader
{
    public static DeploymentConfigurationDto ReadShared(IConfiguration configuration, ServerSharedSettings settings, IHostEnvironment environment)
    {
        return new()
        {
            InstanceName = System.Environment.MachineName,
            Environment = environment.EnvironmentName,
            ApplicationVersion = ApplicationVersion,
            TimeZone = TimeZoneInfo.Local.Id,
            Runtime = RuntimeInformation.FrameworkDescription,
            OperatingSystem = $"{RuntimeInformation.OSDescription} ({RuntimeInformation.ProcessArchitecture})",
            ProcessorCount = System.Environment.ProcessorCount,
            // Not the machine's memory: in a container this is the cgroup limit the process is killed for crossing.
            AvailableMemoryBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes,
            UsedMemoryBytes = System.Environment.WorkingSet,
            Uptime = DateTimeOffset.UtcNow - ProcessStartedAt,
            SupportedCultures = SupportedCultures,
            TrustedOrigins = settings.TrustedOrigins,
            TrustedOriginsRegex = settings.TrustedOriginsRegex().ToString(),
            ForwardedHeadersConfigured = configuration.GetSection("ForwardedHeaders").Exists(),

            OutputCachingEnabled = settings.ResponseCaching?.EnableOutputCaching is true,
            CdnEdgeCachingEnabled = settings.ResponseCaching?.EnableCdnEdgeCaching is true,

            // Null in a standalone api, which renders nothing; Server.Web answers for it there.
            BlazorMode = ReadBlazorMode(configuration),
            PrerenderEnabled = ReadPrerenderEnabled(configuration) is true,

            //#if (sentry == true)
            SentryConfigured = IsSentryConfigured(configuration),
            //#endif
            //#if (appInsights == true)
            AzureMonitorConfigured = IsAzureMonitorConfigured(configuration),
            //#endif
            OtlpExporterConfigured = IsOtlpExporterConfigured(configuration)
        };
    }

    /// <summary>
    /// <see cref="BitFabricSettingsDto"/>, what <c>/bitfabric/v1/settings</c> answers, as far as this project knows it:
    /// whoever maps the address adds what only it knows (See MapBitFabricEndpoints). Read from the configuration and the
    /// endpoints of the process that answers, so in a standalone deployment the api and Server.Web each answer for themselves.
    /// </summary>
    public static async Task<BitFabricSettingsDto> ReadBitFabricSettings(HttpContext context)
    {
        var services = context.RequestServices;
        var configuration = services.GetRequiredService<IConfiguration>();
        var settings = services.GetRequiredService<ServerSharedSettings>();
        var environment = services.GetRequiredService<IHostEnvironment>();
        var renders = configuration.GetSection("WebAppRender").Exists();
        var hasDashboard = string.IsNullOrWhiteSpace(configuration["AspireDashboard:Url"]) is false;

        return new()
        {
            Template = new()
            {
                Version = TemplateVersion,
                Options = new(TemplateOptions)
            },
            Deployment = new()
            {
                Environment = environment.EnvironmentName,
                ApplicationVersion = ApplicationVersion,
                Commit = Commit,
                StartedAt = ProcessStartedAt,
                DotnetVersion = System.Environment.Version.ToString()
            },
            Rendering = new()
            {
                BlazorMode = ReadBlazorMode(configuration),
                PrerenderEnabled = ReadPrerenderEnabled(configuration),
                ServiceWorkerAssetsUrl = renders ? ServiceWorkerAssetsUrl : null
            },
            Caching = new()
            {
                OutputCachingEnabled = settings.ResponseCaching?.EnableOutputCaching is true,
                CdnEdgeCachingEnabled = settings.ResponseCaching?.EnableCdnEdgeCaching is true,
                // CloudflareOptions.Configured, read here as keys: the purge lives in Server.Api, which this project can't reference.
                CloudflareCachePurgeConfigured = string.IsNullOrWhiteSpace(configuration["Cloudflare:ApiToken"]) is false
                                                 && configuration.GetSection("Cloudflare:ZoneIds").Get<string[]>() is { Length: > 0 }
            },
            Security = new()
            {
                StrictTransportSecurity = AppSecurityHeaders.StrictTransportSecurity,
                ContentSecurityPolicy = AppSecurityHeaders.ContentSecurityPolicyOf(environment),
                RateLimitPolicies = ReadRateLimitPolicies(services.GetRequiredService<EndpointDataSource>()),
                TwoFactorRequired = await RequiresTwoFactor(services.GetRequiredService<IAuthorizationPolicyProvider>())
            },
            Languages = new()
            {
                Supported = SupportedCultures,
                Default = CultureInfoManager.InvariantGlobalization ? null : CultureInfoManager.DefaultCulture.Name
            },
            Apps = new()
            {
                AppStoreId = NullIfEmpty(settings.AppStores?.AppStoreId),
                GooglePlayId = NullIfEmpty(settings.AppStores?.GooglePlayId),
                MicrosoftStoreId = NullIfEmpty(settings.AppStores?.MicrosoftStoreId)
            },
            Telemetry = new()
            {
                // In Development everything is exported (See AppBelemetryProcessor and AppLoggingSampler).
                SamplingRatio = environment.IsDevelopment() ? 1 : AppBelemetryProcessor.SamplingRatio,
                DashboardMaxLogCount = hasDashboard ? DashboardMaxTelemetryCount : null,
                DashboardMaxTraceCount = hasDashboard ? DashboardMaxTelemetryCount : null,
                OtlpExporterConfigured = IsOtlpExporterConfigured(configuration),
                //#if (appInsights == true)
                AzureMonitorConfigured = IsAzureMonitorConfigured(configuration),
                //#endif
                //#if (sentry == true)
                SentryConfigured = IsSentryConfigured(configuration)
                //#endif
            }
        };
    }

    /// <summary>
    /// Where Bswup's service worker reads its asset list: Client.Web's <c>ServiceWorkerAssetsManifest</c> at the root
    /// of the front end, which is also Bswup's default.
    /// </summary>
    public const string ServiceWorkerAssetsUrl = "/service-worker-assets.js";

    /// <summary>
    /// How many logs, and how many traces, the Aspire dashboard of a Docker Compose deployment keeps before it drops the
    /// oldest (See DevMcpTelemetryTools).
    /// </summary>
    public const int DashboardMaxTelemetryCount = 100_000;

    /// <summary>
    /// The template version the project's <c>bit.json</c> records, as the build found it (See BitTemplateVersion in this
    /// project's csproj); null when the build found no bit.json.
    /// </summary>
    public static string? TemplateVersion { get; } = Metadata("BitTemplateVersion");

    /// <summary>
    /// The options the project's <c>bit.json</c> records, as the build found them (See BitTemplateOptions in this
    /// project's csproj); empty when it found none. The template's own source has placeholders there instead of values,
    /// which are left out.
    /// </summary>
    public static IReadOnlyDictionary<string, string> TemplateOptions { get; } = ReadTemplateOptions(Metadata("BitTemplateOptions"));

    /// <summary>The app's version, as Directory.Build.props sets it for every project.</summary>
    public static string? ApplicationVersion { get; } = typeof(DeploymentConfigurationReader).Assembly.GetName().Version?.ToString(3);

    /// <summary>
    /// The commit a Release build carries after the '+' of its informational version (IncludeSourceRevisionInInformationalVersion,
    /// see Directory.Build.props); null for a Debug build.
    /// </summary>
    public static string? Commit { get; } = typeof(DeploymentConfigurationReader).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+') is [_, { Length: > 0 } commit] ? commit : null;

    public static DateTimeOffset ProcessStartedAt { get; } = ReadProcessStartedAt();

    /// <summary>The cultures the app is offered in; empty when it runs culture-invariant.</summary>
    public static string[] SupportedCultures => CultureInfoManager.InvariantGlobalization
        ? []
        : [.. CultureInfoManager.SupportedCultures.Select(culture => culture.Culture.Name)];

    private static readonly string[] blazorModes = ["BlazorAuto", "BlazorServer", "BlazorWebAssembly", "BlazorSsr"];

    /// <summary>
    /// The Blazor mode as WebAppRenderOptions binds it, where an unset mode is the enum's first, BlazorAuto. Null in a
    /// process that renders no pages: only one that does has the section (See WebAppRenderOptions).
    /// </summary>
    public static string? ReadBlazorMode(IConfiguration configuration)
    {
        var rendering = configuration.GetSection("WebAppRender");

        return rendering.Exists()
            ? blazorModes.FirstOrDefault(mode => string.Equals(mode, rendering["BlazorMode"], StringComparison.OrdinalIgnoreCase)) ?? blazorModes[0]
            : null;
    }

    /// <summary>Static server rendering sends every page rendered, whatever PrerenderEnabled says. Null where nothing renders.</summary>
    public static bool? ReadPrerenderEnabled(IConfiguration configuration)
    {
        var rendering = configuration.GetSection("WebAppRender");

        return rendering.Exists() ? ReadBlazorMode(configuration) is "BlazorSsr" || rendering.GetValue<bool>("PrerenderEnabled") : null;
    }

    public static bool IsOtlpExporterConfigured(IConfiguration configuration)
        => string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]) is false
           || string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_LOGS_ENDPOINT"]) is false
           || configuration.GetBelemetryOtlpEndpoint() is not null;

    //#if (sentry == true)
    public static bool IsSentryConfigured(IConfiguration configuration) => string.IsNullOrWhiteSpace(configuration["Sentry:Dsn"]) is false;
    //#endif

    //#if (appInsights == true)
    public static bool IsAzureMonitorConfigured(IConfiguration configuration) => string.IsNullOrWhiteSpace(configuration["ApplicationInsights:ConnectionString"]) is false;
    //#endif

    /// <summary>The policies named by the endpoints' <c>[EnableRateLimiting]</c> or <c>RequireRateLimiting</c>.</summary>
    private static string[] ReadRateLimitPolicies(EndpointDataSource endpoints)
    {
        return [.. endpoints.Endpoints
            .Where(endpoint => endpoint.Metadata.GetMetadata<DisableRateLimitingAttribute>() is null)
            .Select(endpoint => endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Whether the policy every signed-in request is held to asks for the <c>amr=mfa</c> claim of AuthPolicies.TFA_ENABLED.</summary>
    private static async Task<bool> RequiresTwoFactor(IAuthorizationPolicyProvider policies)
    {
        var defaultPolicy = await policies.GetDefaultPolicyAsync();
        var fallbackPolicy = await policies.GetFallbackPolicyAsync();

        return new[] { defaultPolicy, fallbackPolicy }.Any(policy => policy?.Requirements.OfType<ClaimsAuthorizationRequirement>()
            .Any(requirement => requirement.ClaimType == AppClaimTypes.AMR && requirement.AllowedValues?.Contains("mfa") is true) is true);
    }

    private static string? Metadata(string key) => typeof(DeploymentConfigurationReader).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .FirstOrDefault(attribute => attribute.Key == key)?.Value is { Length: > 0 } value ? value : null;

    private static Dictionary<string, string> ReadTemplateOptions(string? json)
    {
        Dictionary<string, string> options = [];

        if (json is null)
            return options;

        using var document = JsonDocument.Parse(json);

        foreach (var option in document.RootElement.EnumerateObject())
        {
            if (option.Value.ValueKind is JsonValueKind.String && option.Value.GetString() is { Length: > 0 } value
                && value.StartsWith("bit-option-", StringComparison.Ordinal) is false)
            {
                options[option.Name] = value;
            }
        }

        return options;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static DateTimeOffset ReadProcessStartedAt()
    {
        using var process = Process.GetCurrentProcess();

        return process.StartTime.ToUniversalTime();
    }
}
