//+:cnd:noEmit
using Bit.Belemetry;
using Boilerplate.Client.Core;
using Boilerplate.Shared.Features.Identity;
//#if (offlineDb == true)
using Boilerplate.Workbench.Components.Pages.AppPages.OfflineTodo.Data;
//#endif
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;

namespace Boilerplate.Workbench;

/// <summary>
/// Registers Client.Core's services with stand-ins for what needs the app's server, then the Workbench's own services.
/// </summary>
public static partial class Program
{
    extension(WebApplicationBuilder builder)
    {
        public void AddWorkbenchProjectServices()
        {
            var services = builder.Services;
            var configuration = builder.Configuration;

            // Wins over Client.Core's, which only tries to add one: a view's accent color comes from its own store, not the browser.
            // StaticCss puts the view's accent on the root's bit-accent attribute, which a design system's styles can key on;
            // no stylesheet of bit's reads it here.
            services.AddSingleton(new BitAccentColorConfig { Persistence = BitAccentColorPersistence.None, FirstPaintStrategy = BitAccentColorFirstPaintStrategy.StaticCss });
            services.AddClientCoreProjectServices(configuration);
            // Each view's own, as a page's switch changes one: whether Google's button draws (See SignInHost).
            services.AddScoped(sp =>
            {
                ClientCoreSettings settings = new();
                configuration.Bind(settings);
                settings.StatusPageSummaryUrl = WorkbenchStatusPageService.SampleUrl;
                return settings;
            });

            services.AddHttpContextAccessor();
            // Stand-ins for what the app's client projects provide: device features, permissions, updates, push notifications, storage, sign-in state and error handling.
            services.AddScoped<IBitDeviceCoordinator, WorkbenchDeviceCoordinator>();
            services.AddScoped<IPermissionService, WorkbenchPermissionService>();
            services.AddScoped<IAppUpdateService, WorkbenchAppUpdateService>();
            services.AddScoped<StatusPageService, WorkbenchStatusPageService>();
            //#if (notification == true)
            services.AddScoped<IPushNotificationService, WorkbenchPushNotificationService>();
            //#endif
            //#if (signalR == true)
            // As the server's: holds a tool call of the chat for the user's decision (See WorkbenchAiChatHub).
            services.AddSingleton<BitAiApprovalBroker>();
            //#endif
            services.AddScoped<WorkbenchStorageService>();
            services.AddScoped<IStorageService, WorkbenchViewStorage>();
            services.AddScoped<AuthenticationStateProvider, WorkbenchAuthenticationStateProvider>();
            // The access token, whether the session lately confirmed it's the user, and the refresh that confirms it.
            services.AddScoped<WorkbenchElevation>();
            services.AddScoped<WorkbenchAccess>();
            services.AddScoped<IAuthTokenProvider, WorkbenchAuthTokenProvider>();
            services.AddScoped<IIdentityController, WorkbenchIdentityController>();
            services.AddSingleton<WorkbenchCircuitServices>();
            services.AddScoped<CircuitHandler, WorkbenchCircuitServicesHandler>();
            services.AddSingleton<WorkbenchOneTapSignIn>();
            services.AddSingleton<IOneTapSignInService>(sp => sp.GetRequiredService<WorkbenchOneTapSignIn>());
            services.AddScoped(sp =>
            {
                // Built as the app builds it, while the sign-in state itself comes from the stand-in provider above.
                var authManager = ActivatorUtilities.CreateInstance<AuthManager>(sp);
                authManager.OnInit();
                return authManager;
            });
            services.AddCascadingAuthenticationState();
            //#if (offlineDb == true)
            services.AddScoped<WorkbenchSyncServer>();
            //#endif
            services.AddScoped<ClientExceptionHandlerBase, WorkbenchExceptionHandler>();
            services.AddScoped<CultureService, WorkbenchCultureService>();
            services.AddScoped<SharedExceptionHandler>(sp => sp.GetRequiredService<ClientExceptionHandlerBase>());
            services.AddScoped(sp =>
            {
                // For code that asks for an HttpClient: it points at the Workbench itself, as the Workbench calls no app server, and
                // carries the view's access token, as the app's carries the user's, so what the Workbench serves at the app's
                // addresses knows who asked (See IWorkbenchEndpointRouteBuilderExtensions). The personal data export is answered in
                // the view, from its own account (See WorkbenchExportHandler).
                var request = sp.GetRequiredService<IHttpContextAccessor>().HttpContext?.Request;
                var export = ActivatorUtilities.CreateInstance<WorkbenchExportHandler>(sp);
                export.InnerHandler = new SocketsHttpHandler();
                //#if (offlineDb == true)
                // So is what the app's OfflineDb syncs.
                var syncServer = sp.GetRequiredService<WorkbenchSyncServer>();
                syncServer.InnerHandler = export.InnerHandler;
                export.InnerHandler = syncServer;
                //#endif
                var origin = request is null ? "http://localhost" : $"{request.Scheme}://{request.Host}";
                var httpClient = new HttpClient(new WorkbenchBearerHandler(sp.GetRequiredService<IAuthTokenProvider>()) { InnerHandler = export })
                {
                    BaseAddress = new Uri($"{origin}/")
                };
                httpClient.DefaultRequestHeaders.Add("X-Origin", origin);
                return httpClient;
            });

            services.AddBitBmotionServices(options =>
            {
                options.ReducedMotion = BmotionReducedMotionMode.User;
                // Animates in CSS from the first paint, as content that waits for the circuit stays blank for seconds on a cold start.
                options.Prerender = BmotionPrerenderMode.Animate;
            });

            // The server's and the pages' logs, traces and metrics go where the apps' go, through the exporters
            // ConfigureAppTelemetry adds (AddClientCoreProjectServices applies it): the OTLP endpoint the OTEL_ variables name,
            // which is the Aspire dashboard's while one runs (the app host's ASPIRE_DASHBOARD_OTLP_ENDPOINT_URL, in
            // Properties/launchSettings.json), and Application Insights when the build wrote its connection string in.
            services.AddBitBelemetryServices(options =>
            {
                options.ServiceName = "Boilerplate.Workbench";
                // With no consent banner, a visitor's browser sends what the apps send before a yes, while a developer's sends everything.
                options.Consent.Default = builder.Environment.IsDevelopment() ? BelemetryFeatures.All : ConsentService.TelemetryWithoutAnalytics;
                options.Server.CollectDotnetTelemetry = true;
                // /_blazor and the review relay's /ws/review are WebSockets, one request as long as a tab stays open; what fails within them is still logged.
                options.Server.IgnoredRequestPaths.AddRange(["/_framework", "/_content", "/_blazor", "/ws/review"]);
                options.AddMeters("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Http.Connections");
                // The apps' sampling. The logs too, as no AppLoggingSampler runs here.
                options.AddProcessor(new AppBelemetryProcessor(exportEverything: builder.Environment.IsDevelopment(), sampleLogs: true));
            });

            services.AddWorkbenchServices(configuration);

            services.AddRazorComponents()
                .AddInteractiveServerComponents()
                // Room for the largest page state a browser hands back, at up to four bytes a character once it is JSON-escaped.
                .AddHubOptions(options => options.MaximumReceiveMessageSize = WorkbenchSnapshots.MaxLength * 4);
        }
    }
}
