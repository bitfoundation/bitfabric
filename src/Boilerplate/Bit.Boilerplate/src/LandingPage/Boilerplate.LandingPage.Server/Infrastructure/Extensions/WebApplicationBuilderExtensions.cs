using Bit.Belemetry;

namespace Microsoft.AspNetCore.Builder;

public static class WebApplicationBuilderExtensions
{
    extension(WebApplicationBuilder builder)
    {
        // [mirror] telemetry setup - keep in sync with:
        // - src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/WebApplicationBuilderExtensions.cs (ConfigureTelemetry)
        public void AddLandingTelemetry()
        {
            builder.Services.AddBitBelemetryServices(options =>
            {
                options.Server.CollectDotnetTelemetry = true;
                // /_blazor is a Blazor Server circuit's WebSocket: one request as long as its tab stays open.
                // Health checks are dropped by their path (See LandingTelemetrySampler): these are prefixes, and /health would take /healthcare along.
                options.Server.IgnoredRequestPaths.AddRange(["/_content", "/_framework", "/_blazor", "/service-worker"]);
                options.Traces.IgnoredActivityNames.Add("Microsoft.AspNetCore.Components.HandleEvent");

                options.Traces.Sources.Add("Experimental.Microsoft.Extensions.AI");
                options.Metrics.Meters.Add("Experimental.Microsoft.Extensions.AI");
            });
        }
    }
}
