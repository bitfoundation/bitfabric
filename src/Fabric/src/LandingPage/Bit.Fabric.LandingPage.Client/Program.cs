using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Microsoft.JSInterop;

namespace Bit.Fabric.LandingPage.Client;

public static class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        builder.Configuration.AddLandingPageClientConfigurations(builder.HostEnvironment.Environment);

        // [mirror] the tests' settings for the WebAssembly app - keep in sync with:
        // - src/Client/Bit.Fabric.Client.Web/Program.cs
        // Automated tests point the app at their own api through a `startupParams` function they inject before it boots (See LandingTestServer)
        try
        {
            var js = (IJSInProcessRuntime)builder.Services.BuildServiceProvider().GetRequiredService<IJSRuntime>();
            builder.Configuration.AddInMemoryCollection(js.Invoke<string[]>("startupParams").Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => (string?)p[1]));
        }
        catch { }

        // Swaps the culture WebAssembly started in for the customized one in LandingCultures, Persian calendar included
        LandingCultures.Apply(LandingCultures.Find(CultureInfo.CurrentUICulture.Name) ?? LandingCultures.Default);

        builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

        builder.Services.AddLandingPageClientServices(builder.Configuration);

        var host = builder.Build();

        var logger = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Bit.Fabric.LandingPage.Client");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => logger.LogError(e.ExceptionObject as Exception, "An unhandled exception.");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            logger.LogError(e.Exception, "An unobserved task exception.");
            e.SetObserved();
        };

        await host.RunAsync();
    }
}
