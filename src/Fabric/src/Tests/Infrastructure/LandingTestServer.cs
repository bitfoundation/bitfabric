using Bit.Fabric.LandingPage.Client.Infrastructure.Services;
using Bit.Fabric.LandingPage.Server;
using Bunit;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using LandingProgram = Bit.Fabric.LandingPage.Server.Program;

namespace Bit.Fabric.Tests.Infrastructure;

/// <summary>
/// The landing page, built the way its own Program.Main builds it, next to an <see cref="AppTestServer"/>: the landing page
/// reads the release notes, the assistant and the AI evaluation from that server's api, and links its sign-in to that
/// server's web app, as bitfabric.co does with api.bitfabric.co and app.bitfabric.co.
/// </summary>
public sealed class LandingTestServer : IAsyncDisposable
{
    private WebApplication? app;
    private WebApplicationBuilder? appBuilder;

    /// <param name="environmentName">The environment both run in, Development unless a test sets another (See <see cref="AppTestServer.EnvironmentName"/>).</param>
    public LandingTestServer(IBrowserContext? clientBrowserContext = null, string? environmentName = null)
    {
        AppServer = new(clientBrowserContext) { EnvironmentName = environmentName ?? Environments.Development };

        // The browser's WebAssembly apps, the landing page's and the web app's, read these with the api's address (See AppTestServer.ConfigureBrowserApp)
        AppServer.BrowserAppConfiguration["LandingPageUrl"] = Address.ToString();
        AppServer.BrowserAppConfiguration["WebAppUrl"] = AppServer.WebAppAddress.ToString();
    }

    /// <summary>The api and the web app the landing page reads and links to.</summary>
    public AppTestServer AppServer { get; }

    public WebApplication App => app ?? throw new InvalidOperationException($"{nameof(App)} is null. Call {nameof(Build)} method first.");

    public IServiceCollection AppServiceCollection => appBuilder?.Services ?? throw new InvalidOperationException($"{nameof(AppServiceCollection)} is null. Call {nameof(Build)} method first.");

    public readonly Uri Address = new(AppTestServer.GenerateServerUrl("localhost"));

    /// <param name="configureTestServices">Overrides the landing page's services, the client services it hosts included.</param>
    /// <param name="configureTestConfiguration">Overrides the landing page's configuration.</param>
    /// <param name="configureTestAppConfiguration">Overrides the configuration of <see cref="AppServer"/>'s hosts.</param>
    /// <param name="configureTestAppServices">Overrides the services of <see cref="AppServer"/>'s hosts.</param>
    public LandingTestServer Build(Action<IServiceCollection>? configureTestServices = null,
        Action<ConfigurationManager>? configureTestConfiguration = null,
        Action<ConfigurationManager>? configureTestAppConfiguration = null,
        Action<IServiceCollection>? configureTestAppServices = null)
    {
        if (app != null)
            throw new InvalidOperationException("Server is already built.");

        // The api reads the landing page's pages for the AI evaluation, and the web app links its public pages there
        AppServer.Build(configureTestServices: configureTestAppServices, configureTestConfiguration: configuration =>
        {
            configuration["LandingPageUrl"] = Address.ToString();
            configureTestAppConfiguration?.Invoke(configuration);
        });

        var environmentName = AppServer.EnvironmentName;

        appBuilder = WebApplication.CreateBuilder(options: new()
        {
            EnvironmentName = environmentName,
            ContentRootPath = AppTestServer.ProjectDirectoryOf(typeof(LandingProgram).Assembly.GetName().Name!, "LandingPage"),
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
            ApplicationName = typeof(LandingProgram).Assembly.GetName().Name
        });

        appBuilder.Configuration.Sources.Insert(0, new ChainedConfigurationSource
        {
            Configuration = new ConfigurationBuilder().AddLandingPageClientConfigurations(environmentName).Build()
        });

        appBuilder.Configuration["ServerAddress"] = AppServer.ApiAppAddress.ToString();
        appBuilder.Configuration["WebAppUrl"] = AppServer.WebAppAddress.ToString();
        appBuilder.WebHost.UseUrls(Address.ToString());

        if (environmentName != Environments.Development)
        {
            appBuilder.WebHost.UseStaticWebAssets();
        }

        configureTestConfiguration?.Invoke(appBuilder.Configuration);

        appBuilder.AddLandingPageServices();

        // The version the line that installs bit CLI names, without asking nuget.org (See TestBitCliInstallVersion)
        appBuilder.Services.RemoveAll<IBitCliInstallVersion>();
        appBuilder.Services.AddScoped<IBitCliInstallVersion, TestBitCliInstallVersion>();

        configureTestServices?.Invoke(appBuilder.Services);

        app = appBuilder.Build();

        app.ConfigureLandingPageMiddlewares();

        return this;
    }

    public async Task Start(CancellationToken cancellationToken)
    {
        await AppServer.Start(cancellationToken);
        await App.StartAsync(cancellationToken);
    }

    /// <summary>
    /// A bUnit <see cref="BunitContext"/> that renders the landing page's components in memory with this server's services,
    /// as <see cref="AppTestServer.CreateBunitContext"/> does the app's.
    /// </summary>
    public BunitContext CreateBunitContext()
    {
        var ctx = new BunitContext();

        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        ctx.Services.RemoveAll<HttpClient>();

        var currentBunitServices = ctx.Services.ToList();

        foreach (var descriptor in AppServiceCollection)
        {
            if (currentBunitServices.Any(s => s.ServiceType == descriptor.ServiceType))
                continue;

            ctx.Services.Add(descriptor);
        }

        ctx.SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        return ctx;
    }

    public async ValueTask DisposeAsync()
    {
        if (app != null)
        {
            try
            {
                await app.StopAsync();
            }
            catch (OperationCanceledException) { }
            finally
            {
                await app.DisposeAsync();
            }
        }

        await AppServer.DisposeAsync();
    }
}
