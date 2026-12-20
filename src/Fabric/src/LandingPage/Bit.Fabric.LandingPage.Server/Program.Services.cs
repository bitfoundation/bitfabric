using System.IO.Compression;
using Bit.Belemetry;
using Bit.Bmotion;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Options;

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

            // The api's client for prerendering, from the factory, ahead of the client's own (See AddLandingPageClientServices)
            services.AddHttpClient(LandingApi.HttpClientKey, client => client.BaseAddress = new Uri(configuration["ServerAddress"]
                ?? throw new InvalidOperationException("Set ServerAddress, the api's address.")));
            services.AddKeyedScoped(LandingApi.HttpClientKey, (sp, _) => sp.GetRequiredService<IHttpClientFactory>().CreateClient(LandingApi.HttpClientKey));

            services.AddHttpClient(PageMarkdown.HttpClientName, client => client.DefaultRequestHeaders.UserAgent.ParseAdd(PageMarkdown.UserAgent));
            services.AddSingleton<PageMarkdown>();
            services.AddScoped<ISiteText, ServerSiteText>();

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
}
