using Bit.Belemetry;
using Bit.Butil;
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

        services.TryAddSingleton(_ => new LandingAddresses(configuration));

        // The server registers its own, from its HttpClient factory, before these
        services.TryAddKeyedScoped(LandingApi.HttpClientKey, (sp, _) => new HttpClient { BaseAddress = sp.GetRequiredService<LandingAddresses>().Api });
        services.TryAddScoped<IReleaseNotesClient, ReleaseNotesClient>();
        services.TryAddScoped<IBitCliInstallVersion, ClientBitCliInstallVersion>();
        services.TryAddScoped<ISiteText, NoSiteText>();
        services.TryAddScoped<IPageCompleteness, NoPageCompleteness>();
        services.TryAddScoped<LandingAssistant>();

        LandingThemePresets.RegisterSurfaces();

        services.AddBitBelemetryServices(options =>
        {
            options.ServiceName = "Bit.Fabric.LandingPage";
            options.Metrics.Meters.Add(LandingMetrics.MeterName);
            // The errors and how fast the site runs. What follows one visitor across pages and visits stays off, so the site asks for no consent.
            options.Consent.Default = BelemetryFeatures.Errors | BelemetryFeatures.Logs | BelemetryFeatures.Traces | BelemetryFeatures.Dependencies | BelemetryFeatures.Monitoring;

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
                options.AddAzureMonitorExporter(exporter => configuration.GetRequiredSection("ApplicationInsights").Bind(exporter));
            }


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
            if (assembly.GetManifestResourceStream($"Bit.Fabric.LandingPage.Client.{name}") is { } stream)
            {
                builder.AddJsonStream(stream);
            }
        }

        return builder;
    }
}
