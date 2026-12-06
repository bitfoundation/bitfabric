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
                options.Server.IgnoredRequestPaths.AddRange(["/health", "/alive", "/_content", "/_framework", "/_blazor"]);

                options.Traces.Sources.Add("Experimental.Microsoft.Extensions.AI");
                options.Metrics.Meters.Add("Experimental.Microsoft.Extensions.AI");
            });
        }
    }
}
