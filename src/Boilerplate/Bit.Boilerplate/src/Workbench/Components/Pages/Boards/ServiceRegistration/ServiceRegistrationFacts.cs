//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.ServiceRegistration;

/// <summary>A call in an app's chain of registrations: how deep it is nested, the method, the file it is in, what it adds, and its layer.</summary>
public sealed record ServiceChainStep(int Depth, string Method, string File, string Adds, string Layer);

/// <summary>An app the project builds, and the registrations it runs as it starts, in order.</summary>
public sealed record ServiceChainHost(string Key, string Name, string Where, ServiceChainStep[] Steps);

/// <summary>
/// What the dependency injection board shows, read from the code it points at. The excerpts are the project's code, trimmed
/// to the lines a block is about; what depends on the project's options (push notifications, SignalR, the api Integrated in
/// Server.Web or Standalone) shows only in the projects that have it.
/// </summary>
public static class ServiceRegistrationFacts
{
    public const string SharedFile = "src/Shared/Infrastructure/Extensions/ISharedServiceCollectionExtensions.cs";
    public const string ClientCoreFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/IClientCoreServiceCollectionExtensions.cs";
    public const string ServerSharedFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/WebApplicationBuilderExtensions.cs";
    public const string ClientWebFile = "src/Client/Boilerplate.Client.Web/Program.Services.cs";
    public const string ClientWebProgramFile = "src/Client/Boilerplate.Client.Web/Program.cs";
    public const string ServerWebFile = "src/Server/Boilerplate.Server.Web/Program.Services.cs";
    public const string ServerWebProgramFile = "src/Server/Boilerplate.Server.Web/Program.cs";
    public const string ServerApiFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string ServerApiProgramFile = "src/Server/Boilerplate.Server.Api/Program.cs";
    public const string MauiFile = "src/Client/Boilerplate.Client.Maui/MauiProgram.Services.cs";
    public const string MauiProgramFile = "src/Client/Boilerplate.Client.Maui/MauiProgram.cs";
    public const string WindowsFile = "src/Client/Boilerplate.Client.Windows/Program.Services.cs";
    public const string WindowsProgramFile = "src/Client/Boilerplate.Client.Windows/Program.cs";
    public const string AndroidFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/Extensions/IAndroidServiceCollectionExtensions.cs";
    public const string IosFile = "src/Client/Boilerplate.Client.Maui/Platforms/iOS/Extensions/IIosServiceCollectionExtensions.cs";
    public const string MacFile = "src/Client/Boilerplate.Client.Maui/Platforms/MacCatalyst/Extensions/IMacServiceCollectionExtensions.cs";
    public const string MauiWindowsFile = "src/Client/Boilerplate.Client.Maui/Platforms/Windows/Extensions/IWindowsServiceCollectionExtensions.cs";
    public const string LinuxFile = "src/Client/Boilerplate.Client.Linux/Infrastructure/Extensions/ILinuxServiceCollectionExtensions.cs";
    public const string LinuxProgramFile = "src/Client/Boilerplate.Client.Linux/Program.cs";
    public const string StatusPageServiceFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/StatusPageService.cs";
    public const string StatusPageNoticeFile = "src/Client/Boilerplate.Client.Core/Components/Layout/StatusPageNotice.razor.cs";
    public const string TodoPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/TodoPage.razor.cs";
    public const string AppComponentBaseFile = "src/Client/Boilerplate.Client.Core/Components/AppComponentBase.cs";
    public const string AppJsBridgeFile = "src/Client/Boilerplate.Client.Core/Components/Layout/AppJsBridge.razor.cs";
    public const string TestServicesFile = "src/Tests/Infrastructure/Extensions/TestServiceCollectionExtensions.cs";
    public const string AutoInjectFile = "src/Shared/Infrastructure/Attributes/AutoInjectAttribute.cs";

    public static readonly GuideExcerpt SharedServices = new(SharedFile, """
        public static partial class ISharedServiceCollectionExtensions
        {
            extension(IServiceCollection services)
            {
                public IServiceCollection AddSharedProjectServices(IConfiguration configuration)
                {
                    // Services being registered here can get injected everywhere.

                    services.AddScoped<HtmlRenderer>();
                    services.AddScoped<CultureInfoManager>();

                    services.AddSingleton(TimeProvider.System);

                    services.AddSingleton(sp => sp.GetRequiredService<IOptions<SharedSettings>>().Value);
                    services.TryAddSingleton(sp =>
                    {
                        JsonSerializerOptions options = new JsonSerializerOptions(AppJsonContext.Default.Options);

                        options.TypeInfoResolverChain.Add(IdentityJsonContext.Default);

                        return options;
                    });

                    services.AddSingleton<IValidateOptions<SharedSettings>, SharedSettingsValidator>();
                    services.AddOptions<SharedSettings>()
                        .Bind(configuration)
                        .ValidateOnStart();

                    services.ConfigureAuthorizationCore();

                    services.AddLocalization();
                    services.AddSingleton<IMemoryCache, AppMemoryCache>(); // Extends services.AddMemoryCache()
                    // ... the memory cache's options, and telemetry

                    return services;
                }
            }
        }
        """, [3, 5, 12, 14, 15, 24, 25, 26, 27, 29, 31, 32]);

    public static readonly GuideExcerpt Policies = new(SharedFile, """
        public void ConfigureAuthorizationCore()
        {
            // ... feature values must be unique
            services.AddSingleton<IAuthorizationHandler, FeatureRequirementHandler>();

            services.AddAuthorizationCore(options =>
            {
                options.AddPolicy(AuthPolicies.PRIVILEGED_ACCESS, x => x.RequireClaim(AppClaimTypes.PRIVILEGED_SESSION, "true"));
                options.AddPolicy(AuthPolicies.ELEVATED_ACCESS, x => x.RequireAssertion(ctx => ctx.User.GetElevatedSessionExpiresOn() > TimeProvider.GetUtcNow()));
                options.AddPolicy(AuthPolicies.TFA_ENABLED, x => x.RequireClaim(AppClaimTypes.AMR, "mfa"));
                // ...

                foreach (var feat in AppFeatures.GetGlobalAdminFeatures())
                {
                    options.AddPolicy(feat.Value, policy => policy.AddRequirements(new AppFeatureRequirement(FeatureName: $"{feat.Group.Name}.{feat.Name}", FeatureValue: feat.Value)));
                }
            });
        }
        """, [6, 8, 9, 10, 13, 15]);

    public static readonly GuideExcerpt ClientCoreServices = new(ClientCoreFile, """
        public IServiceCollection AddClientCoreProjectServices(IConfiguration configuration)
        {
            // Services being registered here can get injected in client side (WebAssembly, Android, iOS, Windows, macOS and Linux) + server side (during pre-rendering and Blazor Server)
            services.AddSharedProjectServices(configuration);

            services.AddTransient<IPrerenderStateService, NoOpPrerenderStateService>();

            services.AddScoped<ThemeService>();
            services.AddScoped<CultureService>();
            services.AddScoped<TimeZoneService>();
            services.AddScoped<LazyAssemblyLoader>();
            // ... the in-app dev tools and telemetry
            services.AddScoped<IAuthTokenProvider, ClientSideAuthTokenProvider>();
            services.AddScoped<IExternalNavigationService, DefaultExternalNavigationService>();
            services.AddScoped<FileSaveService>();
            // ...

            services.AddSessioned<PubSubService>();
            services.AddSessioned<SnackBarService>();
            // ... the other sessioned services (stop 5)

            services.AddBitButilServices();
            services.AddBitBlazorUIExtrasServices(trySingleton: AppPlatform.IsBlazorHybrid, accentColor: options =>
            {
                // ...
            });

            // ... the HttpClient's handlers, and:
            services.AddTypedHttpClients(); // See Boilerplate.Shared/Controllers/Readme.md

            return services;
        }
        """, [4, 6, 13, 14, 15, 18, 19, 22, 23, 29]);

    public static readonly GuideExcerpt ClientWebServices = new(ClientWebFile, """
        extension(WebAssemblyHostBuilder builder)
        {
            public void ConfigureServices()
            {
                // The following services are blazor web assembly only.
                // ...
                services.AddClientWebProjectServices(configuration);

                services.AddScoped<HttpClient>(sp =>
                {
                    // ... the server's address, and Client.Core's handlers
                });
                services.AddScoped<ClientExceptionHandlerBase, WebClientExceptionHandler>();
                services.AddScoped<IPrerenderStateService, WebClientPrerenderStateService>(); // One for every api client, as only the first to ask learns how old the page is.
            }
        }

        extension(IServiceCollection services)
        {
            public void AddClientWebProjectServices(IConfiguration configuration)
            {
                services.AddClientCoreProjectServices(configuration);
                // The following services work both in blazor web assembly and server side for pre-rendering and blazor server.

                services.AddScoped<IStorageService, WebStorageService>();
                services.AddScoped<IWebAuthnService, WebAuthnService>();
                services.AddScoped<AccountPinCipher, WebAccountPinCipher>();
                // ...
            }
        }
        """, [3, 7, 13, 20, 22, 25, 26, 27]);

    public static readonly GuideExcerpt CoreDefault = new(ClientCoreFile, """
        services.AddScoped<IExternalNavigationService, DefaultExternalNavigationService>();
        """, [1]);

    public static readonly GuideExcerpt MauiOverride = new(MauiFile, """
        services.AddClientCoreProjectServices(builder.Configuration);
        // ...
        services.AddScoped<IExternalNavigationService, MauiExternalNavigationService>();
        if (AppPlatform.IsWindows is false)
        {
            services.AddScoped<FileSaveService, MauiFileSaveService>();
        }
        // ...
        services.AddSingleton<IStorageService, MauiStorageService>();
        """, [1, 3, 6, 9]);

    public static readonly GuideExcerpt ServerWebOverride = new(ServerWebFile, """
        private static void AddBlazor(WebApplicationBuilder builder)
        {
            // ...
            services.AddScoped<IPrerenderStateService, WebServerPrerenderStateService>();
            services.AddScoped<ClientExceptionHandlerBase, WebServerExceptionHandler>();
            // ...
            services.AddScoped<IAuthTokenProvider, ServerSideAuthTokenProvider>();
            // ... an HttpClient that forwards the request's headers to the api
        }
        """, [4, 5, 7]);

    public static readonly GuideExcerpt TestOverride = new(TestServicesFile, """
        public IServiceCollection AddBrowserlessClientServices()
        {
            services.AddScoped<IStorageService, TestStorageService>();
            services.AddTransient<IAuthTokenProvider, TestAuthTokenProvider>();
            services.AddScoped<AccountPinCipher>();

            return services;
        }
        """, [3, 4]);

    public static readonly GuideExcerpt AddSessioned = new(ClientCoreFile, """
        internal IServiceCollection AddSessioned<TService, TImplementation>()
            where TImplementation : class, TService
            where TService : class
        {
            if (AppPlatform.IsBlazorHybrid)
            {
                return services.AddSingleton<TService, TImplementation>();
            }
            else
            {
                return services.AddScoped<TService, TImplementation>();
            }
        }

        // Two more, the same way: AddSessioned<TService>() for a class on its own, and
        // AddSessioned<TService>(Func<IServiceProvider, TService> implementationFactory) for one a factory builds.
        """, [1, 5, 7, 11, 15, 16]);

    public static readonly GuideExcerpt NativeListens = new(MauiProgramFile, """
        mauiApp.Services.GetRequiredService<PubSubService>()
            .Subscribe(ClientAppMessages.PAGE_DATA_CHANGED, async (args) =>
            {
                var (title, _, __) = ((string?, string?, bool))args!;
                await MainThread.InvokeOnMainThreadAsync(() =>
                {
                    Application.Current!.Windows.First().Title = title ?? "Boilerplate";
                });
            });
        """, [1, 2, 7]);

    public static readonly string[] Sessioned =
    [
        "`PubSubService`: the app's messages between components, and between the pages and the native part",
        "`SnackBarService` and `StatusPageService`: what the user is shown, and the status page's last notice",
        "`AuthenticationStateProvider` and `AuthManager`: the signed-in user and their tokens (one object, registered under both)",
        "`ElevatedAccessService` and `AccountPinCipher`: the session's elevated access and the PIN that guards saved accounts",
        //#if (signalR == true || notification == true)
        "`NotificationPreferenceService`: whether this device wants notifications",
        //#endif
        //#if (signalR == true)
        "`AppHubConnection`: the app's one SignalR connection",
        //#endif
        "`ILocalHttpServer` and `ITelemetryContext`: the app's local server and what its telemetry says about the device"
    ];

    public static readonly GuideExcerpt NewService = new(StatusPageServiceFile, """
        public class StatusPageService(ClientCoreSettings settings, TimeProvider timeProvider, ILogger<StatusPageService> logger)
        {
            public bool IsEnabled => string.IsNullOrWhiteSpace(settings.StatusPageSummaryUrl) is false;

            /// <summary>When the status page was last asked, so a notice rebuilt with the layout (a new culture, for one) needn't ask again.</summary>
            public DateTimeOffset? LastCheckedAt { get; private set; }

            /// <summary>What that ask found.</summary>
            public StatusNotice? LastNotice { get; private set; }

            public async Task<StatusNotice?> GetNotice(CancellationToken cancellationToken)
            {
                // ...
            }
        }
        """, [1, 6, 9]);

    public static readonly GuideExcerpt NewServiceRegistered = new(ClientCoreFile, """
        // The following services must be unique to each app session.
        // ...
        services.AddSessioned<StatusPageService>();
        """, [3]);

    public static readonly GuideExcerpt NewServiceUsed = new(StatusPageNoticeFile, """
        public partial class StatusPageNotice
        {
            [AutoInject] private StatusPageService statusPageService = default!;

            protected override async Task OnAfterFirstRenderAsync()
            {
                await base.OnAfterFirstRenderAsync();

                if (statusPageService.IsEnabled is false)
                    return;
                // ...
            }
        }
        """, [3, 9]);

    public static readonly GuideExcerpt Owned = new(TodoPageFile, """
        Keyboard keyboard => field ??= ScopedServices.GetRequiredService<Keyboard>();

        protected override async Task OnAfterFirstRenderAsync()
        {
            await keyboard.Add(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Ctrl);

            await base.OnAfterFirstRenderAsync();
        }
        """, [1, 5]);

    public static readonly GuideExcerpt OwnedByHand = new("The same, disposed by hand", """
        [AutoInject] private Keyboard keyboard = default!;

        protected override async Task OnAfterFirstRenderAsync()
        {
            await keyboard.Add(ButilKeyCodes.KeyF, () => searchBox.FocusAsync(), ButilModifiers.Ctrl);

            await base.OnAfterFirstRenderAsync();
        }

        protected override async ValueTask DisposeAsync(bool disposing)
        {
            await keyboard.DisposeAsync();
            await base.DisposeAsync(disposing);
        }
        """, [1, 10, 12]);

    public static readonly GuideExcerpt OwningBase = new(AppComponentBaseFile, """
        public partial class AppComponentBase : OwningComponentBase, IAsyncDisposable
        {
            // ...
            public async ValueTask DisposeAsync()
            {
                // ... cancels the component's work, then
                await DisposeAsyncCore();
            }
        }
        """, [1, 7]);

    public static readonly GuideExcerpt Optional = new(AppJsBridgeFile, """
        // Optional: only the Android app registers these, and Scripts/AndroidAppWebOtp.ts and Scripts/AndroidAppPhoneNumberHint.ts
        // start only when they are there and supported.
        androidAppWebOtpService = ScopedServices.GetService<IAndroidAppWebOtpService>();
        androidAppPhoneNumberHintService = ScopedServices.GetService<IAndroidAppPhoneNumberHintService>();
        """, [3, 4]);

    //#if (notification == true)
    public const string PlatformExampleName = "IPushNotificationService";

    public const string PlatformExampleNote = "`IPushNotificationService` is in `Client.Core/Infrastructure/Services/Contracts`, with `PushNotificationServiceBase` beside it for what every implementation shares. Each app has its own, registered in its own file:";

    public static readonly string[][] PlatformExample =
    [
        ["Web (the browser, and the server while it prerenders)", "`WebPushNotificationService`", "`AddClientWebProjectServices`, Client.Web's `Program.Services.cs`"],
        ["Android", "`AndroidPushNotificationService`", "`IAndroidServiceCollectionExtensions.cs`"],
        ["iOS", "`iOSPushNotificationService`", "`IIosServiceCollectionExtensions.cs`"],
        ["macOS", "`MacCatalystPushNotificationService`", "`IMacServiceCollectionExtensions.cs`"],
        ["Windows (MAUI)", "`WindowsPushNotificationService`, in Client.Maui", "`IWindowsServiceCollectionExtensions.cs`"],
        ["Windows Forms", "`WindowsPushNotificationService`, in Client.Windows", "Client.Windows' `Program.Services.cs`"],
        ["Linux", "`LinuxPushNotificationService`, in Client.Linux", "Client.Linux's `ILinuxServiceCollectionExtensions.cs`"]
    ];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string PlatformExampleName = "IStorageService";

    public const string PlatformExampleNote = "`IStorageService`, where the app keeps what it remembers on the device, is in `Client.Core/Infrastructure/Services/Contracts`. Each app has its own, registered in its own file:";

    public static readonly string[][] PlatformExample =
    [
        ["Web (the browser, and the server while it prerenders)", "`WebStorageService`", "`AddClientWebProjectServices`, Client.Web's `Program.Services.cs`"],
        ["Android, iOS, macOS and Windows (MAUI), and Linux", "`MauiStorageService`", "`MauiProgram.Services.cs`"],
        ["Windows Forms", "`WindowsStorageService`", "Client.Windows' `Program.Services.cs`"]
    ];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    // ---- Each app's chain of registrations, for the chain visual: the layer names its color.
    public const string AppLayer = "app";
    public const string ClientLayer = "client";
    public const string ServerLayer = "server";
    public const string SharedLayer = "shared";
    public const string PlatformLayer = "platform";

    public static readonly ServiceChainHost[] Hosts =
    [
        new("wasm", "Web, in the browser", "Blazor WebAssembly",
        [
            new(0, "Program.Main", ClientWebProgramFile, "calls builder.ConfigureServices()", AppLayer),
            new(1, "ConfigureServices()", ClientWebFile, "the browser's own: its HttpClient, its exception handler and the prerendered state it reads", AppLayer),
            new(2, "AddClientWebProjectServices()", ClientWebFile, "the web's: storage, WebAuthn, the PIN cipher, app updates and permissions", AppLayer),
            new(3, "AddClientCoreProjectServices()", ClientCoreFile, "every client's: theme, culture, the sessioned services and the typed api clients", ClientLayer),
            new(4, "AddSharedProjectServices()", SharedFile, "everyone's: settings, TimeProvider, the authorization policies, localization and the memory cache", SharedLayer)
        ]),
        new("server-web", "Web, on the server", "prerendering and Blazor Server, in Server.Web",
        [
            new(0, "Program.Main", ServerWebProgramFile, "calls builder.AddServerWebProjectServices()", AppLayer),
            new(1, "AddServerWebProjectServices()", ServerWebFile, "Server.Web's own settings, then:", AppLayer),
            new(2, "AddClientWebProjectServices()", ClientWebFile, "the web's: storage, WebAuthn, the PIN cipher, app updates and permissions", AppLayer),
            new(3, "AddClientCoreProjectServices()", ClientCoreFile, "every client's: theme, culture, the sessioned services and the typed api clients", ClientLayer),
            new(4, "AddSharedProjectServices()", SharedFile, "everyone's: settings, TimeProvider, the authorization policies, localization and the memory cache", SharedLayer),
            //#if (api == "Integrated")
            new(2, "AddServerApiProjectServices()", ServerApiFile, "the whole api, which Server.Web hosts too: the database, Identity, email, Hangfire and the rest", ServerLayer),
            new(3, "AddServerSharedServices()", ServerSharedFile, "both servers': Aspire's service defaults (health checks, telemetry, resilience), output caching and the cache", ServerLayer),
            new(4, "AddSharedProjectServices()", SharedFile, "everyone's, again", SharedLayer),
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new(2, "AddServerSharedServices()", ServerSharedFile, "both servers': Aspire's service defaults (health checks, telemetry, resilience), output caching and the cache", ServerLayer),
            new(3, "AddSharedProjectServices()", SharedFile, "everyone's, again", SharedLayer),
            new(2, "AddAuthentication().AddJwtBearer()", ServerWebFile, "checks the tokens the api issues, since the api runs on its own", ServerLayer),
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
            new(2, "AddBlazor()", ServerWebFile, "last, so it wins: the server's HttpClient, its exception handler, its prerendered state and its IAuthTokenProvider", AppLayer)
        ]),
        new("maui", "Android, iOS, macOS and Windows", "the MAUI app, Client.Maui",
        [
            new(0, "MauiProgram.CreateMauiApp", MauiProgramFile, "calls builder.ConfigureServices()", AppLayer),
            new(1, "ConfigureServices()", MauiFile, "MAUI's own: WebAuthn, the exception handler, updates, permissions, storage and the WebView", AppLayer),
            new(2, "AddClientCoreProjectServices()", ClientCoreFile, "every client's: theme, culture, the sessioned services and the typed api clients", ClientLayer),
            new(3, "AddSharedProjectServices()", SharedFile, "everyone's: settings, TimeProvider, the authorization policies, localization and the memory cache", SharedLayer),
            new(2, "AddClientMauiProjectAndroidServices()", AndroidFile, "only in the Android build, last: " + AndroidAdds, PlatformLayer),
            new(2, "AddClientMauiProjectIosServices()", IosFile, "only in the iOS build, last: " + PlatformAdds, PlatformLayer),
            new(2, "AddClientMauiProjectMacCatalystServices()", MacFile, "only in the macOS build, last: " + PlatformAdds, PlatformLayer),
            new(2, "AddClientMauiProjectWindowsServices()", MauiWindowsFile, "only in the Windows build, last: " + PlatformAdds, PlatformLayer)
        ]),
        new("linux", "Linux", "the Linux app, Client.Linux, which builds the MAUI app's code",
        [
            new(0, "Program.CreateMauiApp", LinuxProgramFile, "calls MauiProgram.CreateMauiApp(), the MAUI app's own, which calls builder.ConfigureServices()", AppLayer),
            new(1, "ConfigureServices()", MauiFile, "MAUI's own, without the store updates and MAUI's web view, which Linux registers its own way", AppLayer),
            new(2, "AddClientCoreProjectServices()", ClientCoreFile, "every client's: theme, culture, the sessioned services and the typed api clients", ClientLayer),
            new(3, "AddSharedProjectServices()", SharedFile, "everyone's: settings, TimeProvider, the authorization policies, localization and the memory cache", SharedLayer),
            new(2, "AddClientLinuxProjectServices()", LinuxFile, "last, in place of a platform's: " + LinuxAdds, PlatformLayer)
        ]),
        new("windows", "Windows Forms", "the Windows app, Client.Windows",
        [
            new(0, "Program.Main", WindowsProgramFile, "calls services.AddClientWindowsProjectServices(configuration)", AppLayer),
            new(1, "AddClientWindowsProjectServices()", WindowsFile, "the Windows app's own: WebAuthn, the exception handler, updates, permissions, storage and the WebView", AppLayer),
            new(2, "AddClientCoreProjectServices()", ClientCoreFile, "every client's: theme, culture, the sessioned services and the typed api clients", ClientLayer),
            new(3, "AddSharedProjectServices()", SharedFile, "everyone's: settings, TimeProvider, the authorization policies, localization and the memory cache", SharedLayer)
        ]),
        new("api", "The api server", "Server.Api",
        [
            new(0, "Program.Main", ServerApiProgramFile, "calls both of these:", AppLayer),
            new(1, "AddSharedProjectServices()", SharedFile, "everyone's: settings, TimeProvider, the authorization policies, localization and the memory cache", SharedLayer),
            new(1, "AddServerApiProjectServices()", ServerApiFile, "the api's own, through helpers in the same file:", ServerLayer),
            new(2, "AddServerSharedServices()", ServerSharedFile, "both servers': Aspire's service defaults (health checks, telemetry, resilience), output caching and the cache, with AddSharedProjectServices again", ServerLayer),
            new(2, "AddIdentity()", ServerApiFile, "Identity, its tokens and the external sign-in providers that are configured", ServerLayer),
            new(2, "the rest of the method", ServerApiFile, "the database, email, SMS, AI, Hangfire" + PushOnServer, ServerLayer)
        ])
    ];

    //#if (notification == true)
    private const string PushOnServer = " and push notifications";
    private const string AndroidAdds = "its WebOTP service and push notifications";
    private const string PlatformAdds = "push notifications";
    private const string LinuxAdds = "the GTK web view, Velopack's updates, and a push notification service not written yet";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    private const string PushOnServer = "";
    private const string AndroidAdds = "its WebOTP service";
    private const string PlatformAdds = "nothing yet, the place for what only this platform needs";
    private const string LinuxAdds = "the GTK web view and Velopack's updates";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    // ---- Which registrations each app runs, the guide's matrix.
    public static readonly string[] MatrixHead = ["Registered in", "Web, browser", "Web, server", "MAUI", "Linux", "Windows Forms", "Server.Api"];

    public static readonly string[][] Matrix =
    [
        ["`AddSharedProjectServices`", "✓", "✓", "✓", "✓", "✓", "✓"],
        ["`AddClientCoreProjectServices`", "✓", "✓", "✓", "✓", "✓", "–"],
        ["Client.Web's `AddClientWebProjectServices`", "✓", "✓", "–", "–", "–", "–"],
        ["Client.Web's `ConfigureServices`", "✓", "–", "–", "–", "–", "–"],
        ["`MauiProgram.Services.cs`", "–", "–", "✓", "✓", "–", "–"],
        ["MAUI's per platform files", "–", "–", "its platform's", "–", "–", "–"],
        ["Client.Linux's `AddClientLinuxProjectServices`", "–", "–", "–", "✓", "–", "–"],
        ["Client.Windows' `Program.Services.cs`", "–", "–", "–", "–", "✓", "–"],
        ["`AddServerSharedServices`", "–", "✓", "–", "–", "–", "✓"],
        //#if (api == "Integrated")
        ["Server.Api's `Program.Services.cs`", "–", "✓", "–", "–", "–", "✓"],
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        ["Server.Api's `Program.Services.cs`", "–", "–", "–", "–", "–", "✓"],
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        ["Server.Web's `Program.Services.cs`", "–", "✓", "–", "–", "–", "–"]
    ];

    //#if (api == "Integrated")
    public const string ServerWebNote = "Server.Web gets both sides: it prerenders the pages and runs Blazor Server, so it needs the client's services, and it hosts the api too, so it needs the api's. Its `AddBlazor` runs last, so the server's own HttpClient, exception handler and `IAuthTokenProvider` replace the client's.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ServerWebNote = "Server.Web prerenders the pages and runs Blazor Server, so it needs the client's services. The api runs on its own, so Server.Web adds only the servers' shared services and a check of the api's tokens. Its `AddBlazor` runs last, so the server's own HttpClient, exception handler and `IAuthTokenProvider` replace the client's.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly BoardSource[] Sources =
    [
        new(SharedFile),
        new(ClientCoreFile),
        new(ServerSharedFile),
        new(ClientWebFile),
        new(ServerWebFile),
        new(ServerApiFile),
        new(MauiFile),
        new(MauiProgramFile),
        new(AndroidFile),
        new(IosFile),
        new(MacFile),
        new(MauiWindowsFile),
        new(LinuxProgramFile),
        new(LinuxFile),
        new(WindowsFile),
        new(StatusPageServiceFile),
        new(StatusPageNoticeFile),
        new(TodoPageFile),
        new(AppComponentBaseFile),
        new(AppJsBridgeFile),
        new(TestServicesFile),
        new(AutoInjectFile),
        new("Dependency injection in ASP.NET Core Blazor", "https://learn.microsoft.com/aspnet/core/blazor/fundamentals/dependency-injection", "2026-12-05")
    ];
}
