using Boilerplate.Client.Core.Components;

namespace Bit.Belemetry;

public static class ClientCoreBelemetryOptionsExtensions
{
    extension(BelemetryOptions options)
    {
        /// <summary>
        /// What Belemetry needs where the app runs on the user's device, in the browser and the native apps. Prerendering and
        /// Blazor Server run on the server, whose own registration samples (See ConfigureTelemetry).
        /// </summary>
        public BelemetryOptions ConfigureDeviceTelemetry()
        {
            options.AddProcessor(new AppBelemetryProcessor(exportEverything: AppEnvironment.IsDevelopment(), sampleLogs: true));
            // Page views are named after the router's own routes. Belemetry would otherwise find them from the entry assembly and
            // the libraries it references, which a Native AOT app keeps no metadata of, and name the views of Client.Core's pages
            // after their paths.
            options.Browser.PageRouteAssemblies.AddRange(AppRoutes.PageAssemblies);

            return options;
        }
    }
}
