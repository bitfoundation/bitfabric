//+:cnd:noEmit
using Bit.Butil;
using Bit.Belemetry;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Microsoft.Extensions.DependencyInjection;

public static class IServiceCollectionExtensions
{
    public static IServiceCollection AddLandingPageClientServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddLocalization();

        services.AddBitBlazorUIServices();
        services.AddBitBlazorUIExtrasServices();
        services.AddBitButilServices();

        services.TryAddScoped<LazyAssemblyLoader>();
        services.TryAddScoped<LandingConsentPrompt>();
        services.TryAddScoped<LandingTourLauncher>();
        services.TryAddScoped<IWaitlistClient, HttpWaitlistClient>();
        services.TryAddScoped<IStoreListingClient, HttpStoreListingClient>();

        services.AddBitBelemetryServices(options =>
        {
            options.ServiceName = "Boilerplate.LandingPage";
            // Errors are reported from the first moment, as a legitimate interest; everything else waits for consent
            options.Consent.Default = BelemetryFeatures.Errors;

            // The server's and the browser's records, sampled the way the app's are.
            options.AddProcessor(new LandingTelemetrySampler());
            // Blazor's meters but Microsoft.AspNetCore.Components.Lifecycle, a series a minute for each component type.
            options.Metrics.Meters.Remove("Microsoft.AspNetCore.Components*");
            options.Metrics.Meters.AddRange(["Microsoft.AspNetCore.Components", "Microsoft.AspNetCore.Components.Server.Circuits"]);
            options.Browser.DocumentLoad = false;
            options.Browser.RecordSampleRatio = LandingTelemetrySampler.ExportEverything ? 1 : LandingTelemetrySampler.SamplingRatio;
            options.Browser.SlowSpanThreshold = TimeSpan.FromSeconds(1);

            if (string.IsNullOrWhiteSpace(configuration["ApplicationInsights:ConnectionString"]) is false)
            {
                // Application Insights stores every metric point it receives: one per series every five minutes keeps a fifth of them.
                options.AddAzureMonitorExporter(configuration["ApplicationInsights:ConnectionString"]!, exporter => exporter.MetricsExportInterval = TimeSpan.FromMinutes(5));
            }

            //#if (sentry == true)
            if (string.IsNullOrWhiteSpace(configuration["Sentry:Dsn"]) is false)
            {
                options.AddSentryExporter(configuration["Sentry:Dsn"]!);
            }
            //#endif

            // Belemetry reads the OTEL_ variables itself everywhere but in the browser, where App.razor hands them to the runtime
            if (OperatingSystem.IsBrowser() && Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT") is { Length: > 0 } otlpEndpoint)
            {
                options.AddOtlpExporter(otlpEndpoint, otlp =>
                {
                    if (Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_PROTOCOL") is "http/json")
                    {
                        otlp.Protocol = BelemetryOtlpProtocol.HttpJson;
                    }
                });
            }
        });

        return services;
    }

    public static IConfigurationBuilder AddLandingPageClientConfigurations(this IConfigurationBuilder builder, string environment)
    {
        // Embedded in the assembly rather than served from wwwroot, which also lets the server read the client's settings
        var assembly = typeof(IServiceCollectionExtensions).Assembly;

        foreach (var name in new[] { "appsettings.json", $"appsettings.{environment}.json" })
        {
            if (assembly.GetManifestResourceStream($"Boilerplate.LandingPage.Client.{name}") is { } stream)
            {
                builder.AddJsonStream(stream);
            }
        }

        return builder;
    }
}
