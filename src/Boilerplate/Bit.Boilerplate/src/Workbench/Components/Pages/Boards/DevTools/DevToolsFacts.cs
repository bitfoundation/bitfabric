//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.DevTools;

/// <summary>A way to open BevTools: its icon, what the user does, and the panel it opens on.</summary>
public sealed record DevToolsDoor(string IconName, string How, string OpensOn);

/// <summary>Where the app runs: when BevTools is loaded there, what it sees, and a note.</summary>
public sealed record DevToolsRun(string IconName, string Where, string Loads, string Sees, bool Refused = false);

/// <summary>A group of BevTools' panels, and each panel with what it shows.</summary>
public sealed record DevToolsPanelGroup(string Title, (string Name, string Shows)[] Panels);

/// <summary>A section of the diagnostic report: its title, where it comes from, and its lines.</summary>
public sealed record DevToolsReportSection(string Title, string From, string[] Lines);

/// <summary>A request header, what it arrived as, and what the report shows of it.</summary>
public sealed record DevToolsRedaction(string Header, string Arrived, string Shown);

/// <summary>
/// What the in-app dev tools board shows, read from the code it points at. The excerpts are the project's code, trimmed to
/// the lines a block is about.
/// </summary>
public static class DevToolsFacts
{
    public const string AppDevToolsFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Diagnostic/AppDevTools.razor.cs";
    public const string AppBevToolsFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Diagnostic/AppBevTools.cs";
    public const string AppDevToolsPanelFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Diagnostic/AppDevToolsPanel.razor.cs";
    public const string AppStatusPagePanelFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Diagnostic/AppStatusPagePanel.razor.cs";
    public const string DiagnosticReportFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Diagnostic/DiagnosticReport.razor.cs";
    public const string DiagnosticSpacerFile = "src/Client/Boilerplate.Client.Core/Components/Layout/Header/DiagnosticSpacer.razor.cs";
    public const string MainLayoutFile = "src/Client/Boilerplate.Client.Core/Components/Layout/MainLayout.razor.cs";
    public const string ErrorBoundaryFile = "src/Client/Boilerplate.Client.Core/Components/AppErrorBoundary.razor.cs";
    public const string AppTsFile = "src/Client/Boilerplate.Client.Core/Scripts/App.ts";
    public const string ClientServicesFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/IClientCoreServiceCollectionExtensions.cs";
    public const string ClientWebProjectFile = "src/Client/Boilerplate.Client.Web/Boilerplate.Client.Web.csproj";
    public const string ClearAppFilesFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/ClearAppFilesService.cs";
    public const string DiagnosticLoggerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/DiagnosticLog/DiagnosticLogger.cs";
    public const string SharedSettingsFile = "src/Shared/appsettings.json";
    public const string ControllerFile = "src/Server/Boilerplate.Server.Api/Features/Diagnostic/DiagnosticController.cs";
    public const string ServiceFile = "src/Server/Boilerplate.Server.Api/Features/Diagnostic/ServerDiagnosticService.cs";
    //#if (signalR == true)
    public const string HubFile = "src/Server/Boilerplate.Server.Api/Infrastructure/SignalR/AppHub.Diagnostic.cs";
    public const string ChatbotToolsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/SignalR/AppChatbot.Tools.cs";
    //#endif
    public const string DevMcpFile = "src/Server/Boilerplate.Server.Api/Infrastructure/DevMcp/DevMcpDiagnosticTools.cs";
    public const string BevToolsGuideUrl = "https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/BevTools";
    public const string DemosUrl = "https://bitplatform.dev/demos";

    public static readonly DevToolsDoor[] Doors =
    [
        new(BitIconName.TouchPointer, "Tap the header's empty space 7 times", "the App tab"),
        new(BitIconName.KeyboardClassic, "Press Ctrl+Shift+D", "the App tab, then opens and closes it"),
        new(BitIconName.Code, "App.showDevTools() in the browser's console", "the App tab"),
        new(BitIconName.Filter, "App.showDevTools('logs level:error')", "any panel, with a filter for it"),
        new(BitIconName.ErrorBadge, "The Diagnostic button of the error page", "Logs, filtered to the errors")
    ];

    public static readonly GuideExcerpt Spacer = new(DiagnosticSpacerFile, """
        private int clickCount = 0;
        private async Task HandleOnClick()
        {
            if (++clickCount == 7)
            {
                clickCount = 0;
                PubSubService.Publish(ClientAppMessages.SHOW_DEV_TOOLS);
            }
        }
        """, [4, 7]);

    public static readonly GuideExcerpt ErrorBoundary = new(ErrorBoundaryFile, """
        private async Task ShowDiagnostic()
        {
            boundaryRef.Recover();
            await Task.Yield();
            pubSubService.Publish(ClientAppMessages.SHOW_DEV_TOOLS, "logs level:error");
        }
        """, [3, 5]);

    public static readonly GuideExcerpt ShowDevToolsTs = new(AppTsFile, """
        /** Opens BevTools on the app's own panel, or on `panel`: a panel's id, optionally followed by a filter ('logs level:error'). */
        public static showDevTools(panel?: string) {
            return App.jsBridgeObj?.invokeMethodAsync('ShowDevTools', panel ?? null);
        }
        """, [2, 3]);

    public static readonly GuideExcerpt Shortcut = new(MainLayoutFile, """
        await keyboard.Add(ButilKeyCodes.KeyD, OpenDevTools, ButilModifiers.Ctrl | ButilModifiers.Shift);

        // ...

        private void OpenDevTools()
        {
            if (bevToolsLoader.IsActive) return;

            pubSubService.Publish(ClientAppMessages.SHOW_DEV_TOOLS);
        }
        """, [1, 7]);

    public static readonly GuideExcerpt Open = new(AppDevToolsFile, """
        private async Task Open(string? panel)
        {
            // A second ask while the first still downloads BevTools would overtake it, and the loader drops the first's answer.
            if (isOpening) return;

            isOpening = true;

            try
            {
                var (panelId, query) = ParsePanel(panel);

                if (await bevToolsLoader.OpenAsync(panelId, query) || bevToolsLoader.Problem is null) return;

                SnackBarService.Error("Open dev tools", bevToolsLoader.Problem);
            }
            finally
            {
                isOpening = false;
            }
        }
        """, [4, 10, 12, 14]);

    public static readonly DevToolsRun[] Runs =
    [
        new(BitIconName.Code, "Development, every platform", "at startup", "everything, from the first render"),
        new(BitIconName.Devices3, "The Android, iOS, Windows, macOS and Linux apps, every environment", "at startup", "everything, from the first render"),
        new(BitIconName.Globe, "The browser outside Development", "the first time it's opened: Bit.BevTools.wasm is downloaded, then attached", "what happens after that, plus the logs from the app's start, and outside Production Belemetry's timeline"),
        new(BitIconName.Lock, "Blazor Server outside Development", "the first time a user who holds DevTools_Use opens it; anyone else gets a snack bar", "what happens after that, plus the circuit's logs from its start, without the values of the app's objects")
    ];

    public static readonly GuideExcerpt Registration = new(ClientServicesFile, """
        var bevToolsAtStartup = AppEnvironment.IsDevelopment() || AppPlatform.IsBlazorHybrid;
        services.AddBitBevToolsLoaderServices(options =>
        {
            options.RegisterAtStartup = bevToolsAtStartup;
            options.ShowBadge = false;
            // A BevTools attached on demand shows in its Logs panel what was logged before it too: a support session
            // opens it after the problem, not before.
            options.AutoStart = BevToolsAutoStart.Logs;
            // Loaded with Bit.BevTools, for AppBevTools' Belemetry Support panel.
            options.AdditionalAssemblies.Add("Bit.BevTools.Belemetry");
            // A lambda, so this method names no Bit.BevTools type: its body is compiled once Bit.BevTools is loaded.
            options.ConfigureBevTools(static bevToolsOptions => AppBevTools.Configure((BevToolsOptions)bevToolsOptions));
            // One process serves every user on Blazor Server, and BevTools shows them the server side objects of their circuit.
            if (AppPlatform.IsBlazorHybridOrBrowser is false && AppEnvironment.IsDevelopment() is false)
            {
                options.AllowInMultiUserHost = true;
                options.Authorize = static async scopeServices =>
                {
                    var user = (await scopeServices.GetRequiredService<AuthenticationStateProvider>().GetAuthenticationStateAsync()).User;
                    return await scopeServices.GetRequiredService<IAuthorizationService>().IsAuthorized(user, AppFeatures.System.DevTools_Use);
                };
            }
        });
        """, [1, 4, 8, 10, 12, 16, 17, 20]);

    public static readonly GuideExcerpt LazyLoad = new(ClientWebProjectFile, """
        <ItemGroup Condition=" '$(RunAOTCompilation)' != 'true' AND '$(PublishAot)' != 'true' ">
            <BlazorWebAssemblyLazyLoad Condition=" '$(Environment)' != 'Development' " Include="Bit.BevTools.wasm" />
            <BlazorWebAssemblyLazyLoad Condition=" '$(Environment)' != 'Development' " Include="Bit.BevTools.Belemetry.wasm" />
        </ItemGroup>
        """, [1, 2]);

    public static readonly DevToolsPanelGroup[] PanelGroups =
    [
        new("Your components",
        [
            ("Components", "the live tree: each component's parameters, state, services, the handlers it bound, and why it rendered"),
            ("Profiler", "render counts and durations"),
            ("Forms", "the app's forms and their state"),
            ("State", "the app's state"),
            ("Services", "what is registered in DI")
        ]),
        new("What happened",
        [
            ("Timeline", "everything that happened, in order"),
            ("Logs", "what the app logged, with filters"),
            ("Errors", "the errors raised"),
            ("Network", "the HTTP calls"),
            ("JS Interop", "calls between C# and JavaScript"),
            ("Routing", "navigations")
        ]),
        new("The device",
        [
            ("Runtime", "memory, garbage collections, Collect garbage and check"),
            ("Browser", "storage, cookies, caches, the service worker, an accessibility check"),
            ("Diagnostics", "findings with evidence, like a component that renders far more often than it needs to")
        ])
    ];

    public static readonly GuideExcerpt LogsSettings = new(SharedSettingsFile, """
        "BevTools": {
            "Comment": "Logs panel of the in-app dev tools for all projects",
            "LogLevel": {
                "Default": "Information",
                "Polly": "Warning",
                "Microsoft.AspNetCore*": "Warning",
                "StackExchange.Redis.ConnectionMultiplexer": "Warning",
                "ZiggyCreatures.Caching.Fusion.FusionCache": "Warning",
                "System.Net.Http.HttpClient.*.LogicalHandler": "Warning",
                "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware": "None",
                "Microsoft.Extensions.Diagnostics.HealthChecks.DefaultHealthCheckService": "Error"
            }
        },
        """, [1, 4]);

    public static readonly GuideExcerpt DiagnosticLogger = new(DiagnosticLoggerFile, """
        private static readonly ConcurrentQueue<DiagnosticLogDto> store = [];

        /// <summary>
        /// Discards this device's buffer. Called when the signed-in user changes.
        /// </summary>
        public static void ClearStore() => store.Clear();

        // ...

        if (store.Count >= 1_000)
        {
            store.TryDequeue(out var _);
        }
        """, [4, 10]);

    public static readonly DevToolsReportSection[] ReportSections =
    [
        new("Telemetry context", "the device",
        [
            "UserId, UserSessionId, ClientAppSessionId",
            "Platform, AppVersion, WebView (in a hybrid app)",
            "TimeZone, ClientDateTime, Culture",
            "Environment, IsOnline"
        ]),
        new("Runtime", "where the app runs",
        [
            "IsDynamicCodeCompiled, IsDynamicCodeSupported, Is Aot",
            "Privileged process, and ServerGC and ConcurrentGC where the runtime reports them"
        ]),
        //#if (signalR == true || notification == true)
        new("Tests", "the http path alone",
        [
            //#if (notification == true)
            "Subscription exists: true",
            "Test push requested.",
            //#endif
            //#if (signalR == true)
            "SignalR test message delivered: with custom action.",
            //#endif
        ]),
        //#endif
        new("The call", "the server",
        [
            "Via: Http",
            "Client IP, Client port, IsFromCDN",
            "Protocol, Endpoint (without the query string)",
            "Trace => the HTTP trace identifier"
        ]),
        new("The caller", "the server",
        [
            "IsAuthenticated, UserSessionId when signed in",
            //#if (multitenant == true)
            "TenantId",
            //#endif
            "Culture => C: culture, UC: UI culture"
        ]),
        new("Headers", "the server", ["every request header, by name, credentials redacted"]),
        new("Deployment", "the server",
        [
            "Environment, Base url, Web app url",
            "Server UTC"
        ])
    ];

    public static readonly DevToolsRedaction[] Redactions =
    [
        new("Authorization", "Bearer eyJhbGciOiJIUzI1NiIs…SflKxwRJSM", "Bearer eyJhbGciOi...SflKxwRJSM"),
        new("Authorization", "Basic dXNlcjpwYXNz", "Basic (redacted)"),
        new("Cookie", "access_token=…; theme=dark", "access_token, theme (values redacted)"),
        new("X-Api-Key", "k_live_…", "(present, redacted)"),
        new("User-Agent", "Mozilla/5.0 (Linux; Android 15) …", "Mozilla/5.0 (Linux; Android 15) …")
    ];

    public static readonly GuideExcerpt Redact = new(ServiceFile, """
        private static readonly string[] credentialHeaders = ["Proxy-Authorization", "X-Api-Key", "Api-Key", "X-Auth-Token", "X-Access-Token", "X-Csrf-Token", "X-Xsrf-Token"];

        private static string ReadHeaderValue(string name, string value)
        {
            if (string.Equals(name, "Authorization", StringComparison.OrdinalIgnoreCase))
            {
                // ... the scheme, then the credential
                return credential.Length > 20
                    ? $"{scheme} {credential[..10]}...{credential[^10..]}"
                    : $"{scheme} (redacted)";
            }

            if (string.Equals(name, "Cookie", StringComparison.OrdinalIgnoreCase))
            {
                // ... the cookies' names
                return $"{string.Join(", ", names)} (values redacted)";
            }

            if (credentialHeaders.Contains(name, StringComparer.OrdinalIgnoreCase))
                return "(present, redacted)";

            return value;
        }
        """, [1, 8, 9, 10, 16, 19, 20, 22]);

    //#if (signalR == true || notification == true)
    public const string ShowMoreWhy = "In the App tab it waits for Show more, since the round trip sends a test push or a test SignalR message; the `/diagnostic` page runs it as it opens.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string ShowMoreWhy = "In the App tab it waits for Show more; the `/diagnostic` page runs it as it opens.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly string[][] Paths =
    [
        ["`DiagnosticController.PerformDiagnostic`", "the `/diagnostic` page and the App tab", "anonymous"],
        //#if (signalR == true)
        ["`AppHub.GetDiagnosticReport`", "the same page, over the websocket it already holds", "anonymous"],
        //#endif
        ["`GetDiagnosticReport` on `/dev-mcp`", "a developer's AI agent", "global admin + 2FA"]
    ];

    public static readonly GuideExcerpt Service = new(ServiceFile, """
        call.AppendLine($"Via: {via}");
        // The proxy's address rather than the visitor's, unless ForwardedHeaders:KnownIPNetworks trusts that hop.
        call.AppendLine($"Client IP: {connection.RemoteIpAddress}");
        call.AppendLine($"Client port: {connection.RemotePort}");
        call.AppendLine($"IsFromCDN: {request.IsFromCDN().ToString().ToLowerInvariant()}");
        """, [1, 2, 3]);

    //#if (signalR == true)
    public static readonly GuideExcerpt Hub = new(HubFile, """
        [HubMethodName(SharedAppMessages.GetDiagnosticReport)]
        public string[] GetDiagnosticReport([FromServices] ServerDiagnosticService diagnostic)
        {
            // Azure SignalR runs the hub with no ambient ASP.NET Core request, so IHttpContextAccessor is never set (See
            // AppHub.Chatbot.cs). The handshake's context is exactly the request whose forwarding is in question.
            serviceProvider.GetRequiredService<IHttpContextAccessor>().HttpContext = Context.GetHttpContext();

            return diagnostic.BuildSections(DiagnosticReportSource.SignalR);
        }
        """, [6, 8]);
    //#endif

    //#if (sentry == true && appInsights == true)
    public const string Trackers = "the error page, the logs, and Sentry and Application Insights all get it";
    //#elif (sentry == true)
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string Trackers = "the error page, the logs and Sentry all get it";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (appInsights == true)
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string Trackers = "the error page, the logs and Application Insights all get it";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string Trackers = "the error page, the logs and the telemetry the app exports all get it";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt ThrowTestError = new(AppDevToolsPanelFile, """
        // The first click throws the unexpected error, which every error tracker gets: the apps keep only a share of the
        // known ones, as the server does (See AppBelemetryProcessor).
        private static bool throwKnownException = true;

        private static async Task ThrowTestException()
        {
            await Task.Delay(250);

            throwKnownException = !throwKnownException;

            throw throwKnownException
                ? new DomainLogicException("Something bad happened.").WithData("TestData", 2)
                : new InvalidOperationException("Something critical happened.").WithData("TestData", 1);
        }
        """, [9, 12, 13]);

    public static readonly GuideExcerpt ClearAppFiles = new(ClearAppFilesFile, """
        await authManager.SignOutAll(default);

        await storageService.Clear(); // Blazor Hybrid stores key/value pairs outside webview's storage.

        await ClearWebStorages();

        // ...

        if (AppPlatform.IsBlazorHybrid is false)
        {
            await jsRuntime.InvokeVoidAsync("BitBswup.forceRefresh", cancellationToken); // Clears cache storages and uninstalls service-worker.
        }
        else
        {
            navigationManager.Refresh(forceReload: true);
        }
        """, [1, 3, 5, 11, 15]);

    public static readonly GuideExcerpt Hangfire = new(AppDevToolsPanelFile, """
        private async Task OpenHangfireDashboard()
        {
            await AuthManager.RefreshToken(requestedBy: nameof(OpenHangfireDashboard));

            await userController.UpdateSession(new()
            {
                AppVersion = TelemetryContext.AppVersion,
                // ...
            }, CurrentCancellationToken);

            await externalNavigationService.NavigateTo(NavigationManager.ToAbsoluteUri("hangfire").ToString());
        }
        """, [3, 5, 11]);

    public static readonly GuideExcerpt Configure = new(AppBevToolsFile, """
        public static class AppBevTools
        {
            public const string AppPanelId = "app";

            public const string StatusPanelId = "status";

            public static void Configure(BevToolsOptions options)
            {
                // Before BevTools' other extension panels, so they are the first tabs after the built-in ones.
                options.AddPanel<AppDevToolsPanel>(AppPanelId, "App", order: 0);
                options.AddPanel<AppStatusPagePanel>(StatusPanelId, "Status", order: 1);
            }
        }
        """, [7, 10, 11]);

    public static readonly GuideExcerpt NewPanel = new("Your tab, in AppBevTools.Configure", """
        options.AddPanel<MyFeaturePanel>("my-feature", "My feature");
        """, [1]);

    public static readonly BoardSource[] Sources =
    [
        new(AppDevToolsFile),
        new(AppBevToolsFile),
        new(AppDevToolsPanelFile),
        new(AppStatusPagePanelFile),
        new(DiagnosticReportFile),
        new(DiagnosticSpacerFile),
        new(MainLayoutFile),
        new(ErrorBoundaryFile),
        new(AppTsFile),
        new(ClientServicesFile),
        new(ClientWebProjectFile),
        new(ClearAppFilesFile),
        new(DiagnosticLoggerFile),
        new(SharedSettingsFile),
        new(ControllerFile),
        new(ServiceFile),
        //#if (signalR == true)
        new(HubFile),
        new(ChatbotToolsFile),
        //#endif
        new(DevMcpFile),
        new("The bit BevTools guide", BevToolsGuideUrl),
        new("bit platform's demo apps", DemosUrl)
    ];
}
