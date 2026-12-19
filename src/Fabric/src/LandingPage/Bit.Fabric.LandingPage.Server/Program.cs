#if Development
using Bit.Fabric.Server.Web.Infrastructure.Services;
#endif

namespace Bit.Fabric.LandingPage.Server;

public static partial class Program
{
    public static async Task Main(string[] args)
    {
#if Development
        Console.OutputEncoding = System.Text.Encoding.UTF8;
#endif

        // [mirror] the server keeps its cultures under -p:InvariantGlobalization=true - keep in sync with:
        // - src/Server/Bit.Fabric.Server.Web/Program.cs (ConfigureGlobalization)
        Environment.SetEnvironmentVariable("DOTNET_SYSTEM_GLOBALIZATION_INVARIANT", "false");

        var builder = WebApplication.CreateBuilder(options: new()
        {
            Args = args,
            ContentRootPath = AppContext.BaseDirectory
        });

        // The client's settings go in first, so the server's own files and environment override them
        builder.Configuration.Sources.Insert(0, new ChainedConfigurationSource
        {
            Configuration = new ConfigurationBuilder().AddLandingPageClientConfigurations(builder.Environment.EnvironmentName).Build()
        });

        builder.AddLandingPageServices();

        var app = builder.Build();

        var logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Bit.Fabric.LandingPage.Server");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => logger.LogError(e.ExceptionObject as Exception, "An unhandled exception.");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            logger.LogError(e.Exception, "An unobserved task exception.");
            e.SetObserved();
        };

        app.ConfigureLandingPageMiddlewares();

#if Development
        await FileWatcherService.StartAsync(app);
#endif

        await app.RunAsync();
    }
}
