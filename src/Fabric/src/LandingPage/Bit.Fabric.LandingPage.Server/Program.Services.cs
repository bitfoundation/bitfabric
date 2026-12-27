using System.IO.Compression;
using Bit.Belemetry;
using Bit.Bmotion;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.StackExchangeRedis;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace Bit.Fabric.LandingPage.Server;

public static partial class Program
{
    extension(WebApplicationBuilder builder)
    {
        public void AddLandingPageServices()
        {
            var services = builder.Services;
            var configuration = builder.Configuration;

            LandingServerSettings settings = new();
            configuration.Bind(settings);
            services.AddSingleton(settings);

            services.AddSingleton<IValidateOptions<LandingServerSettings>, LandingServerSettingsValidator>();
            services.AddOptions<LandingServerSettings>()
                .Bind(configuration)
                .ValidateOnStart();

            builder.AddLandingTelemetry();

            // [mirror] the data-protection keys in Redis - keep in sync with:
            // - src/Server/Bit.Fabric.Server.Web/Program.Services.cs
            // The old and the new container of a deployment, and the next deployment's, read the same keys, which protect the
            // circuit tickets of the pages the edge keeps (See NonExpiringCircuitTickets). Absent when the app host runs without
            // a container runtime.
            if (string.IsNullOrEmpty(configuration.GetConnectionString("redis-persistent")) is false)
            {
                builder.AddKeyedRedisClient("redis-persistent", settings =>
                {
                    settings.DisableHealthChecks = true;
                    settings.DisableTracing = true;
                });
                services.AddDataProtection();
                services.AddOptions<KeyManagementOptions>().Configure<IServiceProvider>((options, serviceProvider) =>
                    options.XmlRepository = new RedisXmlRepository(() => serviceProvider.GetRequiredKeyedService<IConnectionMultiplexer>("redis-persistent").GetDatabase(), "landingpage:data-protection-keys"));
            }

            // The api's client for prerendering and Blazor Server, ahead of the client's own (See AddLandingPageClientServices).
            // It calls ServerSideHttpClientBaseAddress, the api's address inside the deployment, when there is one.
            var serverAddress = new Uri(configuration["ServerAddress"] ?? throw new InvalidOperationException("Set ServerAddress, the api's address."));
            var serverSideAddress = Uri.TryCreate(configuration["ServerSideHttpClientBaseAddress"], UriKind.Absolute, out var address) ? address : null;
            services.AddHttpClient(LandingApi.HttpClientKey, client => client.BaseAddress = serverSideAddress ?? serverAddress);
            services.AddKeyedScoped(LandingApi.HttpClientKey, (sp, _) => CreateApiClient(sp, configuration, serverAddress, serverSideAddress));

            services.AddHttpClient(PageMarkdown.HttpClientName, client => client.DefaultRequestHeaders.UserAgent.ParseAdd(PageMarkdown.UserAgent));
            services.AddSingleton<PageMarkdown>();
            services.AddScoped<ISiteText, ServerSiteText>();
            services.AddScoped<IPageCompleteness, ServerPageCompleteness>();

            services.AddHttpClient(ServerBitCliInstallVersion.HttpClientName);
            services.AddSingleton<ServerBitCliInstallVersion>();
            services.AddScoped<IBitCliInstallVersion>(sp => sp.GetRequiredService<ServerBitCliInstallVersion>());

            services.AddMemoryCache();

            // The client's services, for prerendering; the server's own above come first
            services.AddLandingPageClientServices(configuration);
            // bit Bmotion needs this outside WebAssembly, where the home page's pictures create its services once it's loaded
            services.AddBitBmotionServices();

            // The page's script gets the browser's endpoint too, as it can't post to the server's gRPC one. Without the OTEL_
            // variables, which Aspire sets, the server posts there as well, rather than to Belemetry's localhost:4318.
            if (configuration.GetBrowserOtlpEndpoint() is { } browserOtlp)
            {
                var serverEndpointConfigured = string.IsNullOrWhiteSpace(configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]) is false;
                services.Configure<BelemetryOptions>(options => options.AddOtlpExporter(otlp =>
                {
                    otlp.BrowserEndpoint = browserOtlp.Endpoint;
                    if (serverEndpointConfigured is false)
                    {
                        otlp.Endpoint = browserOtlp.Endpoint;
                    }
                }));
            }

            services.AddRazorComponents()
                .AddInteractiveServerComponents()
                .AddInteractiveWebAssemblyComponents();
            NonExpiringCircuitTickets.Add(services);

            // Pages set no antiforgery cookie, so a CDN can cache them
            services.AddSingleton<IAntiforgery, LandingAntiforgery>();

            services.AddHttpContextAccessor();
            services.TryAddSingleton(TimeProvider.System);

            // [mirror] the host's forwarded headers pass turned off - keep in sync with:
            // - src/Server/Bit.Fabric.Server.Shared/Infrastructure/Extensions/WebApplicationBuilderExtensions.cs
            // ASPNETCORE_FORWARDEDHEADERS_ENABLED, which aspire publish sets, runs that pass ahead of UseLandingForwardedHeaders:
            // it applies X-Forwarded-For from any peer, after which the site's pass trusts no X-Forwarded-Host.
            // The pass IIS integration runs out of process trusts the ASP.NET Core Module alone, and stays.
            if (configuration.GetValue<bool>("ForwardedHeaders_Enabled"))
            {
                services.PostConfigure<ForwardedHeadersOptions>(options => options.ForwardedHeaders = ForwardedHeaders.None);
            }

            // [mirror] response compression options - keep in sync with:
            // - src/Server/Bit.Fabric.Server.Shared/Infrastructure/Extensions/WebApplicationBuilderExtensions.cs
            services.AddResponseCompression(opts =>
            {
                opts.EnableForHttps = true;
                opts.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/octet-stream", "image/svg+xml"]).ToArray();
                opts.Providers.Add<ZstandardCompressionProvider>();
                opts.Providers.Add<BrotliCompressionProvider>();
                opts.Providers.Add<GzipCompressionProvider>();
            })
                .Configure<BrotliCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest)
                .Configure<GzipCompressionProviderOptions>(options => options.Level = CompressionLevel.Fastest);

            services.AddOutputCache(options =>
            {
                // The addresses in these files come from the request's host
                options.AddPolicy(LandingOutputCaches.SeoFiles, policy => policy.Expire(TimeSpan.FromHours(1)).SetVaryByHost(true));
                // A failure isn't stored, so a recovery shows on the next probe, while a healthy mail server isn't signed in to on every probe
                options.AddPolicy(LandingOutputCaches.Health, policy => policy.Expire(TimeSpan.FromMinutes(5)).SetVaryByQuery([]));
                options.AddPolicy(LandingOutputCaches.ResponseCache, new LandingResponseCachePolicy());
            });

            services.AddHealthChecks();
        }
    }

    // [mirror] the server's calls to the api for a visitor - keep in sync with:
    // - src/Server/Bit.Fabric.Server.Web/Program.Services.cs
    /// <summary>
    /// The api counts an anonymous caller by address, so a call made here for a visitor tells it the visitor's, which
    /// UseLandingForwardedHeaders resolved; it would otherwise count every visitor as this server.
    /// </summary>
    private static HttpClient CreateApiClient(IServiceProvider sp, IConfiguration configuration, Uri serverAddress, Uri? serverSideAddress)
    {
        var api = sp.GetRequiredService<IHttpClientFactory>().CreateClient(LandingApi.HttpClientKey);

        if (sp.GetRequiredService<IHttpContextAccessor>().HttpContext is not { } visitor)
            return api;

        var forwardedHeaders = configuration.GetSection("ForwardedHeaders");
        string HeaderName(string key, string defaultName) => forwardedHeaders.GetValue(key, defaultName)!;

        if (visitor.Connection.RemoteIpAddress is { } ip)
        {
            api.DefaultRequestHeaders.Add(HeaderName(nameof(ForwardedHeadersOptions.ForwardedForHeaderName), ForwardedHeadersDefaults.XForwardedForHeaderName), ip.ToString());
        }

        // Reached at its address inside the deployment, the api still builds its links and redirects on its public one
        if (serverSideAddress is not null)
        {
            api.DefaultRequestHeaders.Add(HeaderName(nameof(ForwardedHeadersOptions.ForwardedProtoHeaderName), ForwardedHeadersDefaults.XForwardedProtoHeaderName), serverAddress.Scheme);
            api.DefaultRequestHeaders.Add(HeaderName(nameof(ForwardedHeadersOptions.ForwardedHostHeaderName), ForwardedHeadersDefaults.XForwardedHostHeaderName), serverAddress.Authority);
        }

        foreach (var userAgent in visitor.Request.Headers.UserAgent)
        {
            api.DefaultRequestHeaders.UserAgent.TryParseAdd(userAgent);
        }

        return api;
    }
}
