//+:cnd:noEmit
using Bunit;
using Hangfire;
using System.Net.Sockets;
using System.Collections.Concurrent;
//#if (notification == true)
using System.Buffers.Text;
using System.Security.Cryptography;
//#endif
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Infrastructure;

/// <summary>
/// Test server, capable of running backend API and Blazor Server UI for integration and UI tests using Playwright.
/// </summary>
public partial class AppTestServer(IBrowserContext? ClientBrowserContext = null) : IAsyncDisposable
{
    private WebApplication? webApp;
    private WebApplicationBuilder? webAppBuilder;
    private Func<WebApplication>? buildWebApp;
    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif
    private WebApplication? apiApp;
    private WebApplicationBuilder? apiAppBuilder;
    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#endif

    public WebApplication WebApp => webApp ?? throw new InvalidOperationException($"{nameof(WebApp)} is null. Call {nameof(Build)} method first.");

    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif
    /// <summary>
    /// Server.Api, a host of its own next to <see cref="WebApp"/>, which forwards /api to it - the way the
    /// two are deployed. The database, Hangfire and the captured identity e-mails live here, so resolve them from its services.
    /// </summary>
    public WebApplication ApiApp => apiApp ?? throw new InvalidOperationException($"{nameof(ApiApp)} is null. Call {nameof(Build)} method first.");
    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#else
    /// <summary>
    /// The host Server.Api's services live in - the database, Hangfire and the captured identity e-mails among them.
    /// The api is integrated into Server.Web, so that is <see cref="WebApp"/> itself.
    /// </summary>
    public WebApplication ApiApp => WebApp;
    //#endif

    public IServiceCollection WebAppServiceCollection => webAppBuilder?.Services ?? throw new InvalidOperationException($"{nameof(WebAppServiceCollection)} is null. Call {nameof(Build)} method first.");
    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif
    public IServiceCollection ApiAppServiceCollection => apiAppBuilder?.Services ?? throw new InvalidOperationException($"{nameof(ApiAppServiceCollection)} is null. Call {nameof(Build)} method first.");
    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#else
    /// <summary>The registrations of the host Server.Api's services live in (See <see cref="ApiApp"/>).</summary>
    public IServiceCollection ApiAppServiceCollection => WebAppServiceCollection;
    //#endif

    /// <summary>
    /// The environment both hosts run in, Development unless a test sets another. Production sends what a deployment
    /// sends - the security headers and the app-wide content security policy among them - over plain http, since
    /// UseHttpsRedirection finds no https port to redirect to. Its configuration has no appsettings.Development.json, so the
    /// database's connection strings come from the ones it was migrated with (See <see cref="TestsAssemblyInitializer.ConnectionStrings"/>)
    /// and the settings a deployment has to set from <see cref="DeploymentSettings"/>.
    /// <para>
    /// <see cref="AppEnvironment"/> is one value for the whole test process, and Build sets it, so a test that builds a
    /// server outside Development is [DoNotParallelize].
    /// </para>
    /// </summary>
    public string EnvironmentName { get; init; } = Environments.Development;

    /// <summary>
    /// A test value, made for this run, for each setting the app refuses to start without outside Development, where
    /// appsettings.Development.json no longer sets it and a deployment sets its own. Both hosts and the browser's
    /// WebAssembly app get them (See <see cref="ConfigureBrowserApp"/>).
    /// </summary>
    private static IEnumerable<KeyValuePair<string, string?>> DeploymentSettings =>
    [
        //#if (notification == true)
        // Client.Web's appsettings.json asks for the public half of web push's key pair, and outside Development the app
        // refuses the template's.
        new("AdsPushVapid:PublicKey", webPushPublicKey.Value),
        //#endif
        //#if (captcha == "reCaptcha")
        new("GoogleRecaptchaSecretKey", "test-recaptcha-secret-key"),
        new("GoogleRecaptchaSiteKey", "test-recaptcha-site-key"),
        //#endif
    ];
    //#if (notification == true)

    private static readonly Lazy<string> webPushPublicKey = new(() =>
    {
        using var keyPair = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var publicKey = keyPair.ExportParameters(includePrivateParameters: false).Q;

        return Base64Url.EncodeToString([0x04, .. publicKey.X!, .. publicKey.Y!]);
    });
    //#endif

    /// <summary>
    /// Settings the browser's WebAssembly app starts with besides this server's api address (See
    /// <see cref="ConfigureBrowserApp"/>). A client setting a test changes through <c>configureTestConfiguration</c> reaches
    /// the app under Blazor Server, which reads the server's configuration, but not under WebAssembly, which reads its own.
    /// Set before <see cref="Start"/>.
    /// </summary>
    public Dictionary<string, string> BrowserAppConfiguration { get; } = [];

    /// <summary>False only for the server that migrates the database during that very start (See <see cref="TestsAssemblyInitializer"/>).</summary>
    internal bool WaitsForSharedStart { get; init; } = true;

    private string? environmentBeforeBuild;

    /// <summary>
    /// Under localhost rather than an IP: WebAuthn only takes a domain as its relying party id.
    /// </summary>
    public readonly Uri WebAppAddress = new(GenerateServerUrl("localhost"));

    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif
    /// <summary>
    /// A host other than <see cref="WebAppAddress"/>'s, as in a real deployment: cookies ignore the port, so under
    /// the same host name the api's cookies would reach the web app as well.
    /// </summary>
    public readonly Uri ApiAppAddress = new(GenerateServerUrl("127.0.0.1"));
    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#else
    public Uri ApiAppAddress => WebAppAddress;
    //#endif

    /// <param name="configureTestServices">
    /// Overrides the services of Server.Web and Server.Api alike, so the test does not have to know which of the two a
    /// service lives in. Prefer it to the two below.
    /// </param>
    /// <param name="configureTestWebAppServices">Overrides Server.Web's services, the client services it hosts included.</param>
    /// <param name="configureTestApiAppServices">Overrides Server.Api's services.</param>
    /// <param name="configureTestConfiguration">Overrides Server.Web's and Server.Api's configuration.</param>
    /// <param name="configureTestEndpoints">
    /// Maps endpoints only this test needs on <see cref="WebApp"/>, the origin the app is served from, such as a stand-in for
    /// a third party the app calls (See <see cref="FakeStatusPage"/>).
    /// </param>
    public AppTestServer Build(Action<IServiceCollection>? configureTestServices = null,
        Action<IServiceCollection>? configureTestWebAppServices = null,
        Action<IServiceCollection>? configureTestApiAppServices = null,
        Action<ConfigurationManager>? configureTestConfiguration = null,
        Action<IEndpointRouteBuilder>? configureTestEndpoints = null)
    {
        if (webApp != null)
            throw new InvalidOperationException("Server is already built.");

        if (WaitsForSharedStart)
        {
            TestsAssemblyInitializer.EnsureStarted();
        }

        environmentBeforeBuild = AppEnvironment.Current;

        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        apiApp = BuildApi(configureTestServices, configureTestApiAppServices, configureTestConfiguration);

        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif
        buildWebApp = () => BuildWebApp(configureTestServices, configureTestWebAppServices, configureTestApiAppServices, configureTestConfiguration, configureTestEndpoints);
        webApp = buildWebApp();

        return this;
    }

    private WebApplication BuildWebApp(Action<IServiceCollection>? configureTestServices,
        Action<IServiceCollection>? configureTestWebAppServices,
        Action<IServiceCollection>? configureTestApiAppServices,
        Action<ConfigurationManager>? configureTestConfiguration,
        Action<IEndpointRouteBuilder>? configureTestEndpoints)
    {
        webAppBuilder = WebApplication.CreateBuilder(options: new()
        {
            EnvironmentName = EnvironmentName,
            //#if (api == "Standalone")
            //#if (IsInsideProjectTemplate)
            /*
            //#endif
            ContentRootPath = ProjectDirectoryOf(typeof(Server.Web.Program).Assembly.GetName().Name!),
            // The build output's wwwroot, not the source one: the build adds files there that the project folder lacks,
            // such as the _framework/bit.blazor.*.es2019.js scripts every page loads Blazor with.
            WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
            //#if (IsInsideProjectTemplate)
            */
            //#endif
            //#endif
            ApplicationName = typeof(Server.Web.Program).Assembly.GetName().Name
        });

        //#if (api == "Standalone")
        // As in a real deployment, ServerAddress is Server.Api's own address: Server.Web's HttpClient calls it, JwtBearer
        // reads its discovery document there, and /api is forwarded to it.
        //#endif
        webAppBuilder.Configuration["ServerAddress"] = ApiAppAddress.ToString();
        webAppBuilder.Configuration["WebAppUrl"] = WebAppAddress.ToString();
        webAppBuilder.WebHost.UseUrls(WebAppAddress.ToString());

        AppEnvironment.Set(webAppBuilder.Environment.EnvironmentName);

        webAppBuilder.Configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");

        if (EnvironmentName != Environments.Development)
        {
            webAppBuilder.Configuration.AddInMemoryCollection([.. TestsAssemblyInitializer.ConnectionStrings, .. DeploymentSettings]);

            // The files under _content - Bit.BlazorUI's styles and scripts, the app's own, Blazor's - are where a publish
            // copies them, and the build only lists them in a manifest, which the host reads in Development alone.
            webAppBuilder.WebHost.UseStaticWebAssets();
        }

        configureTestConfiguration?.Invoke(webAppBuilder.Configuration);

        webAppBuilder.AddTestWebProjectServices();
        webAppBuilder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider, TestTimeProvider>());

        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        if (EnvironmentName != Environments.Development)
        {
            // Outside Development JwtBearer only reads the discovery document over https, and Server.Api serves it over http here.
            webAppBuilder.Services.Configure<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme,
                options => options.RequireHttpsMetadata = false);
        }

        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        // The HttpClient the app's services get here, the typed api clients among them (See AppClient.HttpClient).
        webAppBuilder.Services.AddTransient(BuildAppHttpClient);

        if (ClientBrowserContext is null)
        {
            // No browser signs in on this server, so the test does it through AuthManager (See AddBrowserlessClientServices).
            webAppBuilder.Services.AddBrowserlessClientServices();
        }

        configureTestServices?.Invoke(webAppBuilder.Services);
        configureTestWebAppServices?.Invoke(webAppBuilder.Services);
        //#if (api == "Integrated")
        configureTestApiAppServices?.Invoke(webAppBuilder.Services);
        //#endif

        var app = webAppBuilder.Build();

        //#if (api == "Integrated")
        InitializeDatabase(app);

        //#endif
        app.ConfigureMiddlewares();
        //#if (api == "Standalone" && signalR == true)
        //#if (IsInsideProjectTemplate)
        /*
        //#endif

        // The app's HttpClient comes to this host rather than to Server.Api (See BuildAppHttpClient), and so does its hub
        // connection, which takes that HttpClient's address: forwarded to Server.Api as /api is.
        app.MapForwarder("/app-hub/{**catch-all}", ApiAppAddress.ToString());
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        configureTestEndpoints?.Invoke(app);

        TrackRateLimiters(app);

        return app;
    }

    /// <summary>Migrates the database before the middlewares read it, as the app's own Program does.</summary>
    private void InitializeDatabase(WebApplication app)
    {
        if (WaitsForSharedStart is false)
        {
            TestsAssemblyInitializer.InitializeDatabase(app).GetAwaiter().GetResult();
        }
    }

    /// <summary>
    /// Stops Server.Web the way a deployment or an app pool recycle stops it, then starts a new one at the same address,
    /// as the next server.
    /// </summary>
    public async Task RestartWebApp(CancellationToken cancellationToken)
    {
        // See DisposeAsync.
        Microsoft.IdentityModel.Logging.LogHelper.Logger = Microsoft.IdentityModel.Abstractions.NullIdentityModelLogger.Instance;

        await StopAndDispose(webApp);
        webApp = buildWebApp!();
        await webApp.StartAsync(cancellationToken);
    }

    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif
    /// <summary>
    /// Builds Server.Api the way its own Program.Main does.
    /// </summary>
    private WebApplication BuildApi(Action<IServiceCollection>? configureTestServices,
        Action<IServiceCollection>? configureTestApiAppServices,
        Action<ConfigurationManager>? configureTestConfiguration)
    {
        var apiAppBuilder = this.apiAppBuilder = WebApplication.CreateBuilder(options: new()
        {
            EnvironmentName = EnvironmentName,
            ApplicationName = typeof(Server.Api.Program).Assembly.GetName().Name,
            ContentRootPath = ProjectDirectoryOf(typeof(Server.Api.Program).Assembly.GetName().Name!)
        });

        // The links the api builds (e-mail confirmation, reset password, ...) point at the web app, which is another host here.
        apiAppBuilder.Configuration["WebAppUrl"] = WebAppAddress.ToString();
        apiAppBuilder.WebHost.UseUrls(ApiAppAddress.ToString());

        AppEnvironment.Set(apiAppBuilder.Environment.EnvironmentName);

        apiAppBuilder.Configuration.AddSharedConfigurations();

        if (EnvironmentName != Environments.Development)
        {
            apiAppBuilder.Configuration.AddInMemoryCollection([.. TestsAssemblyInitializer.ConnectionStrings, .. DeploymentSettings]);
        }

        configureTestConfiguration?.Invoke(apiAppBuilder.Configuration);

        apiAppBuilder.Services.AddSharedProjectServices(apiAppBuilder.Configuration);
        Server.Api.Program.AddServerApiProjectServices(apiAppBuilder);
        apiAppBuilder.AddTestApiProjectServices();
        apiAppBuilder.Services.Replace(ServiceDescriptor.Singleton<TimeProvider, TestTimeProvider>());

        configureTestServices?.Invoke(apiAppBuilder.Services);
        configureTestApiAppServices?.Invoke(apiAppBuilder.Services);

        var app = apiAppBuilder.Build();

        InitializeDatabase(app);

        Server.Api.Program.ConfigureMiddlewares(app);

        TrackRateLimiters(app);

        return app;
    }

    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#endif
    public async Task Start(CancellationToken cancellationToken)
    {
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        // The api first: the web app forwards to it and validates tokens against its discovery document.
        await ApiApp.StartAsync(cancellationToken);
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif
        await WebApp.StartAsync(cancellationToken);
        if (ClientBrowserContext is not null)
        {
            await ConfigureBrowserApp(ClientBrowserContext);
        }
    }

    /// <summary>
    /// Points the WebAssembly app in <paramref name="context"/>'s pages at this server's api, with
    /// <see cref="BrowserAppConfiguration"/> and, outside Development, <see cref="DeploymentSettings"/>, through the
    /// <c>startupParams</c> Client.Web's Program.cs reads as it starts.
    /// </summary>
    public Task ConfigureBrowserApp(IBrowserContext context)
    {
        string[] startupParams =
        [
            $"ServerAddress={ApiAppAddress}",
            .. (EnvironmentName == Environments.Development ? [] : DeploymentSettings).Select(setting => $"{setting.Key}={setting.Value}"),
            .. BrowserAppConfiguration.Select(setting => $"{setting.Key}={setting.Value}")
        ];

        return context.AddInitScriptAsync($"window.startupParams = function() {{ return {JsonSerializer.Serialize(startupParams)}; }};");
    }

    /// <summary>
    /// Waits until Hangfire reports no more background jobs waiting or running (enqueued + processing == 0).
    /// Actions like sending an e-mail are handled by Hangfire background jobs, so tests call this to deterministically
    /// wait for that work to finish instead of polling for its side effects (e.g. an e-mail being captured by CapturingBackgroundJobClient).
    /// </summary>
    public async Task WaitForBackgroundJobsToComplete(CancellationToken cancellationToken)
    {
        var monitoringApi = ApiApp.Services.GetRequiredService<JobStorage>().GetMonitoringApi();

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            var statistics = monitoringApi.GetStatistics();
            if (statistics.Enqueued is 0 && statistics.Processing is 0)
                return;

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException("Hangfire background jobs did not complete within 30 seconds.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }

    /// <summary>
    /// Returns the newest captured e-mail addressed to <paramref name="email"/> that satisfies <paramref name="predicate"/>,
    /// or throws after a timeout. E-mails are captured synchronously as they are requested (See
    /// <see cref="TestIdentityEmailService"/>), so the message is normally already present; the short poll only guards
    /// against a caller reading a hair before the triggering request finished.
    /// </summary>
    public async Task<CapturedEmail> WaitForCapturedEmail(string email, Func<CapturedEmail, bool> predicate, CancellationToken cancellationToken)
    {
        var store = ApiApp.Services.GetRequiredService<EmailCaptureStore>();

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            // Newest-first so a freshly requested code wins over an earlier (now expired) one still in the capture.
            var match = store.Captured.Reverse().FirstOrDefault(capturedEmail => capturedEmail.IsTo(email) && predicate(capturedEmail));
            if (match is not null)
                return match;

            if (DateTimeOffset.UtcNow >= deadline)
            {
                var recipients = store.Captured.Select(capturedEmail => capturedEmail.ToEmailAddress).Distinct().ToArray();
                throw new InvalidOperationException(
                    $"No captured e-mail addressed to '{email}' matched within the timeout. " +
                    $"Captured {store.Captured.Count} e-mail(s) to: [{string.Join(", ", recipients)}].");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }

    /// <summary>
    /// Returns the newest text message captured for <paramref name="phoneNumber"/>, in E.164 as the app normalizes it, or
    /// throws after a timeout (See <see cref="TestPhoneService"/>).
    /// </summary>
    public async Task<CapturedSms> WaitForCapturedSms(string phoneNumber, CancellationToken cancellationToken)
    {
        var store = ApiApp.Services.GetRequiredService<SmsCaptureStore>();

        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            var match = store.Captured.Reverse().FirstOrDefault(sms => sms.PhoneNumber == phoneNumber);
            if (match is not null)
                return match;

            if (DateTimeOffset.UtcNow >= deadline)
            {
                throw new InvalidOperationException(
                    $"No text message to '{phoneNumber}' was captured within the timeout. " +
                    $"Captured {store.Captured.Count} message(s) to: [{string.Join(", ", store.Captured.Select(sms => sms.PhoneNumber).Distinct())}].");
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }

    /// <summary>
    /// A new client of the api, with a user of its own (See <see cref="AppClient"/>).
    /// </summary>
    public AppClient CreateAppClient()
    {
        if (ClientBrowserContext is not null)
            throw new InvalidOperationException("A browser drives this server, so the app's services here are the browser's, not the in-memory ones an AppClient keeps its user's tokens in (See AddBrowserlessClientServices). Sign in through the browser's pages instead.");

        return new(this);
    }

    /// <summary>
    /// An HttpClient that sends its requests straight to Server.Api, with no handler of the app's in between: an error
    /// response stays a response, nothing is retried and no header is added. The caller disposes it.
    /// </summary>
    /// <param name="handler">
    /// The transport, such as an <see cref="HttpClientHandler"/> that does not follow redirects. A plain one when null.
    /// </param>
    public HttpClient CreateRawHttpClient(HttpMessageHandler? handler = null)
    {
        return new HttpClient(handler ?? new HttpClientHandler()) { BaseAddress = ApiAppAddress };
    }

    private HttpClient BuildAppHttpClient(IServiceProvider services)
    {
        var httpClient = new HttpClient(services.GetRequiredService<HttpMessageHandlersChainFactory>().Invoke())
        {
            BaseAddress = WebAppAddress
        };

        // The origin the api builds its links for (e-mail confirmation and the rest), which the app's clients send as well: the
        // address of the page being rendered, as Server.Web's own HttpClient sends it.
        var pageRequest = services.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request;
        httpClient.DefaultRequestHeaders.Add("X-Origin", (pageRequest?.Host.HasValue is true ? pageRequest.GetBaseUrl() : WebAppAddress).ToString());

        return httpClient;
    }

    /// <summary>
    /// Creates a bUnit <see cref="BunitContext"/> for rendering the client app's pages/components in-memory
    /// (no browser and no WebAssembly runtime) while still talking to this running test server for real HTTP calls,
    /// which is dramatically faster than a full Playwright end-to-end run and lets a test focus on a single
    /// page/component.
    /// </summary>
    /// <param name="configureServices">
    /// Overrides services of this context alone, after the server's are copied in, such as one a component under test calls
    /// that the test stands in for. The server keeps its own.
    /// </param>
    public BunitContext CreateBunitContext(Action<IServiceCollection>? configureServices = null)
    {
        var ctx = new BunitContext();

        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        // These bUnit services will be replaced with the real server services below, so remove them first to avoid duplicates.
        ctx.Services.RemoveAll<HttpClient>();
        ctx.Services.RemoveAll<IAuthorizationService>();
        ctx.Services.RemoveAll<AuthenticationStateProvider>();
        ctx.Services.RemoveAll<IAuthorizationPolicyProvider>();

        var currentBunitServices = ctx.Services.ToList();

        // Share the whole server container (same as Blazor Server), except the services that only work with a
        // live Blazor circuit - bUnit already registered its own working test doubles for these.
        foreach (var descriptor in webAppBuilder!.Services)
        {
            if (currentBunitServices.Any(s => s.ServiceType == descriptor.ServiceType))
                continue;

            ctx.Services.Add(descriptor);
        }

        // There is no browser storage (nor HttpContext) in bUnit, so fake it in-memory (also used by the API
        // integration tests). Registered last so it wins over the server-side storage copied above.
        ctx.Services.AddScoped<IStorageService, TestStorageService>();

        configureServices?.Invoke(ctx.Services);

        ctx.SetRendererInfo(new RendererInfo("Server", isInteractive: true));

        ctx.RenderTree.Add<AppBitParams>();

        return ctx;
    }

    public async ValueTask DisposeAsync()
    {
        if (environmentBeforeBuild is not null && EnvironmentName != Environments.Development)
        {
            AppEnvironment.Set(environmentBeforeBuild);
        }

        // IdentityModel keeps one logger for the whole process, the first host's that set it. Once that host is gone its
        // Windows event log provider throws on every token validation of the hosts still running.
        Microsoft.IdentityModel.Logging.LogHelper.Logger = Microsoft.IdentityModel.Abstractions.NullIdentityModelLogger.Instance;

        await StopAndDispose(webApp);
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        await StopAndDispose(apiApp);
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        await ReleaseLeftovers();
    }

    private static async Task StopAndDispose(WebApplication? app)
    {
        if (app != null)
        {
            try
            {
                await app.StopAsync();
            }
            catch (OperationCanceledException) { }
            catch (AggregateException exception) when (exception.Flatten().InnerExceptions.All(inner => inner is OperationCanceledException)) { }
            finally
            {
                await app.DisposeAsync();
            }
        }
    }

    //#if (api == "Standalone")
    //#if (IsInsideProjectTemplate)
    /*
    //#endif
    /// <summary>
    /// The source directory of a server project, which its host uses as the content root - as <c>dotnet run</c> does - so
    /// it reads that project's own appsettings.json and wwwroot: Server.Web and Server.Api both ship an appsettings.json,
    /// and only one of the two can land in this project's output. Found by walking up from <see cref="AppContext.BaseDirectory"/>
    /// (See Server.Web's FileWatcherService.FindSrcDirectory).
    /// </summary>
    internal static string ProjectDirectoryOf(string projectName)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var projectDirectory = Path.Combine(directory.FullName, "Server", projectName);
            if (File.Exists(Path.Combine(projectDirectory, $"{projectName}.csproj")))
                return projectDirectory;
        }

        throw new DirectoryNotFoundException($"No Server/{projectName} directory was found above {AppContext.BaseDirectory}.");
    }

    //#if (IsInsideProjectTemplate)
    */
    //#endif
    //#endif
    /// <summary>Every port this test run has handed out, so no two test servers ever get the same one.</summary>
    private static readonly ConcurrentDictionary<int, byte> handedOutPorts = new();

    /// <summary>
    /// A free port under <paramref name="host"/>. Kestrel binds localhost to both 127.0.0.1 and ::1 and fails when either
    /// is taken, so for localhost a port is only handed out once it is free on both.
    /// </summary>
    internal static string GenerateServerUrl(string host)
    {
        while (true)
        {
            var port = Random.Shared.Next(20_000, 32_768);

            if (handedOutPorts.TryAdd(port, 0) is false || IsTaken(IPAddress.Loopback, port))
                continue;

            if (host is "localhost" && Socket.OSSupportsIPv6 && IsTaken(IPAddress.IPv6Loopback, port))
                continue;

            return $"http://{host}:{port}/";
        }
    }

    private static bool IsTaken(IPAddress address, int port)
    {
        using var listener = new TcpListener(address, port);
        try
        {
            listener.Start();
            return false;
        }
        catch (SocketException exception)
        {
            return address.AddressFamily is AddressFamily.InterNetwork || exception.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied;
        }
    }
}
