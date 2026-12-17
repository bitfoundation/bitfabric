//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorModes;

/// <summary>A page that starts the app: its file, the project it's in, how the app runs from it and the Blazor script it loads.</summary>
public sealed record BlazorModesHost(string File, string Project, string Runs, string Script, string IconName);

/// <summary>A step of a page's first load, and what a crawler or the reader sees by then.</summary>
public sealed record BlazorModesLoadStep(string What, string Sees, bool IsContent);

/// <summary>A service worker mode: how it loads on the first visit and the next ones, what works with no network, what to choose it for and its demo.</summary>
public sealed record BlazorModesWorkerMode(string Name, string Line, string FirstVisit, string NextVisits, string Offline, string ChooseFor, string Demo, bool IsDefault);

//#if (offlineDb != true)
/// <summary>A device's first visits under Blazor Auto: where each visit runs and what the visit measured.</summary>
public sealed record BlazorModesAutoDevice(string Name, string Note, BlazorModesAutoVisit[] Visits);

/// <summary>One visit: on the server or in the browser, and whether the device was measured fast while it started.</summary>
public sealed record BlazorModesAutoVisit(bool InBrowser, bool MeasuredFast);

//#endif
/// <summary>
/// What the Blazor modes, pre-rendering and PWA board shows, read from the code it points at. The file that holds
/// WebAppRender follows the api option: Server.Api's appsettings.json when the api is integrated into Server.Web,
/// Server.Web's own when it's standalone. The excerpts are the project's code, trimmed to the lines a block is about.
/// </summary>
public static class BlazorModesFacts
{
    public const string AppRazorFile = "src/Server/Boilerplate.Server.Web/Components/App.razor";
    public const string WebIndexFile = "src/Client/Boilerplate.Client.Web/wwwroot/index.html";
    public const string MauiIndexFile = "src/Client/Boilerplate.Client.Maui/wwwroot/index.html";
    public const string WorkbenchAppFile = "src/Workbench/Components/App.razor";
    public const string RoutesFile = "src/Client/Boilerplate.Client.Core/Components/Routes.razor";
    public const string ServerWebSettingsFile = "src/Server/Boilerplate.Server.Web/ServerWebSettings.cs";
    public const string MiddlewaresFile = "src/Server/Boilerplate.Server.Web/Program.Middlewares.cs";
    public const string LaunchSettingsFile = "src/Server/Boilerplate.Server.Web/Properties/launchSettings.json";
    public const string SsrLayoutFile = "src/Server/Boilerplate.Server.Web/Components/Layout/SsrLayout.razor";
    public const string PrerenderStateFile = "src/Shared/Infrastructure/Services/Contracts/IPrerenderStateService.cs";
    public const string ServiceWorkerFile = "src/Client/Boilerplate.Client.Web/wwwroot/service-worker.published.js";
    public const string DevServiceWorkerFile = "src/Client/Boilerplate.Client.Web/wwwroot/service-worker.js";
    public const string ClientWebProjectFile = "src/Client/Boilerplate.Client.Web/Boilerplate.Client.Web.csproj";
    public const string BswupScriptFile = "src/Client/Boilerplate.Client.Core/Scripts/bswup.ts";
    public const string AppClientCoordinatorFile = "src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs";
    public const string SolutionFile = "Boilerplate.slnx";

    //#if (api == "Integrated")
    public const string AppSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";
    public const string DevAppSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.Development.json";
    public const string AppSettingsNote = "With the api integrated into Server.Web, Server.Web reads Server.Api's appsettings files, so `WebAppRender` is in Server.Api's `appsettings.json`.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string AppSettingsFile = "src/Server/Boilerplate.Server.Web/appsettings.json";
    public const string DevAppSettingsFile = "src/Server/Boilerplate.Server.Web/appsettings.Development.json";
    public const string AppSettingsNote = "With the api standalone, Server.Web renders the pages and Server.Api only serves the api, so `WebAppRender` is in Server.Web's own `appsettings.json`.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    /// <summary>The three pages the app starts from, one per way it runs.</summary>
    public static readonly BlazorModesHost[] Hosts =
    [
        new("App.razor", "Server.Web", "Blazor Server, WebAssembly, Auto and static SSR", "bit.blazor.web.es2019.js", BitIconName.Server),
        new("index.html", "Client.Web", "Blazor WebAssembly standalone, from any static host", "blazor.webassembly.js", BitIconName.Globe),
        new("index.html", "Client.Maui", "Blazor Hybrid: the Android, iOS, macOS, Windows and Linux apps", "bit.blazor.webview.es2019.js", BitIconName.CellPhone)
    ];

    //#if (offlineDb != true)
    /// <summary>Three devices' first three visits under Blazor Auto, as AppClientCoordinator and App.razor decide them.</summary>
    public static readonly BlazorModesAutoDevice[] AutoDevices =
    [
        new("A fast phone", "fast from the start", [new(false, true), new(true, true), new(true, true)]),
        new("A slow phone", "slow on every visit", [new(false, false), new(false, false), new(false, false)]),
        new("A phone busy at first", "another app took its processor on the first visit", [new(false, false), new(false, true), new(true, true)])
    ];

    public static readonly GuideExcerpt SlowDevice = new(AppClientCoordinatorFile, """
        private async Task KeepSlowDevicesOnBlazorServer()
        {
            var scriptMs = (await performance.GetLongAnimationFrames()).SelectMany(f => f.Scripts).Sum(s => s.Duration);

            // Blazor WebAssembly takes load off the server, but this device lacks the processing power to boot it quickly,
            // so it is better off staying on Blazor Server. A later visit that measures it fast enough lets it go back.
            if (scriptMs >= 50)
            {
                await localStorage.SetItem(StayOnBlazorServerKey, "true");
            }
            else
            {
                await localStorage.RemoveItem(StayOnBlazorServerKey);
            }
        }
        """, [3, 7, 9, 13]);

    public static readonly GuideExcerpt StayOnServer = new(AppRazorFile, """
        const start = Blazor.start;
        const resourceHashKeys = () => Object.keys(localStorage).filter(k => k.startsWith('blazor-resource-hash'));
        Blazor.start = options => {
            if (sessionStorage.getItem('@AppReconnectIndicator.StartOnWebAssemblyKey')) {
                sessionStorage.removeItem('@AppReconnectIndicator.StartOnWebAssemblyKey');
            } else if (localStorage.getItem('@AppClientCoordinator.StayOnBlazorServerKey')) {
                resourceHashKeys().forEach(k => localStorage.removeItem(k));
            }
            window.blazorAutoStart = { resourceHashes: Object.fromEntries(resourceHashKeys().map(k => [k, localStorage.getItem(k)])) };
            return start(options);
        };
        """, [6, 7]);

    //#endif
    /// <summary>A first load with pre-rendering off.</summary>
    public static readonly BlazorModesLoadStep[] LoadOff =
    [
        new("The server sends the host page with its loading screen", "a spinner", false),
        new("The browser downloads and starts the Blazor runtime", "a spinner", false),
        new("Blazor draws the page, ready to use", "the page", true)
    ];

    /// <summary>A first load with pre-rendering on.</summary>
    public static readonly BlazorModesLoadStep[] LoadOn =
    [
        new("The server renders the page and sends its HTML", "the page", true),
        new("The runtime starts in the background", "the page, not yet clickable", true),
        new("Blazor takes over the same page, ready to use", "the page", true)
    ];

    /// <summary>
    /// The mode the service worker ships with: FullOffline, which the offline database needs, AlwaysPrerender in a store made
    /// with the Sales module, which ships pre-rendered, or NoPrerender.
    /// </summary>
    //#if (offlineDb == true)
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DefaultWorkerMode = "FullOffline";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#elif (module == "Sales")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DefaultWorkerMode = "AlwaysPrerender";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public const string DefaultWorkerMode = "NoPrerender";
    //#endif

    /// <summary>Whether the project ships with pre-rendering on: a store made with the Sales module is found through its product pages.</summary>
    //#if (module == "Sales")
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const bool PrerenderShipsOn = true;
    public const string PrerenderDefault = "A store made with the Sales module ships with it on, as it is found through its product pages:";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public const bool PrerenderShipsOn = false;
    public const string PrerenderDefault = "It's off by default:";
    //#endif

    /// <summary>The four modes of the service worker, in the order its file lists them.</summary>
    public static readonly BlazorModesWorkerMode[] WorkerModes =
    [
        new("FullOffline", "Traditional PWA: downloads everything, then runs",
            "Shows its download progress until every file is cached, then starts", "Starts from the cache",
            "Every page", "Apps that must work offline, with a local database", "todo-offline.bitfabric.co/offline-todo", ShipsWith("FullOffline")),
        new("NoPrerender", "Modern PWA: starts at once, caches as it goes",
            "Starts at once and loads files as pages need them", "Starts from the cache; files fill in as pages are visited",
            "Only pages visited before", "Installability and push; pre-rendering off", "adminpanel.bitfabric.co", ShipsWith("NoPrerender")),
        new("InitialPrerender", "Pre-rendered HTML on the first visit only",
            "Shows the server's pre-rendered page while the runtime loads", "Starts from the cache, with no pre-rendering on the server",
            "Only pages visited before", "SEO and a fast first visit; pre-rendering on", "todo.bitfabric.co", ShipsWith("InitialPrerender")),
        new("AlwaysPrerender", "Pre-rendered HTML on every load",
            "Shows the server's pre-rendered page while the runtime loads", "Fetches the pre-rendered page again, on every load",
            "Only pages visited before", "Content at once on slow phones too; pre-rendering on", "sales.bitfabric.co", ShipsWith("AlwaysPrerender"))
    ];

    public static readonly GuideExcerpt Mirror = new(AppRazorFile, """
        @* [mirror] host page head tags, stylesheet and script list - keep in sync with: *@
        @* - src/Client/Boilerplate.Client.Web/wwwroot/index.html *@
        @* - src/Client/Boilerplate.Client.Maui/wwwroot/index.html *@
        @* - src/Workbench/Components/App.razor *@
        """, [1]);

    public static readonly GuideExcerpt CommonHead = new(WebIndexFile, """
        <meta charset="utf-8">
        <meta name="theme-color" content="#FFFFFF" media="(prefers-color-scheme: light)">
        <meta name="theme-color" content="#292929" media="(prefers-color-scheme: dark)">
        <meta name="viewport" content="width=device-width, initial-scale=1.0, viewport-fit=cover">

        <link href="favicon.ico" rel="icon" type="image/x-icon" />
        <link href="images/icons/bit-icon-512.png" rel="apple-touch-icon" sizes="512x512" />
        <link href="manifest.json" rel="manifest" />

        <link href="_content/Bit.BlazorUI/styles/bit.blazorui.css" rel="stylesheet" />
        <link href="_content/Bit.BlazorUI.Icons/styles/bit.blazorui.icons.css" rel="stylesheet" />
        <link href="_content/Bit.BlazorUI.Assets/styles/bit.blazorui.assets.css" rel="stylesheet" />
        <link href="_content/Bit.BlazorUI.Extras/styles/bit.blazorui.extras.css" rel="stylesheet" />
        <link href="_content/Boilerplate.Client.Core/styles/app.css" rel="stylesheet" />
        """, [2, 3, 6, 7, 8]);

    public static readonly GuideExcerpt CommonScripts = new(WebIndexFile, """
        <script src="_framework/blazor.webassembly.js" autostart="false"></script>
        <script src="_content/Bit.Bswup/bit-bswup.js" blazorScript="_framework/blazor.webassembly.js" updateInterval="60" updateOnVisibility="true"></script>
        <script src="_content/Bit.Bswup/bit-bswup.progress.js"></script>
        <script src="_content/Bit.Butil/bit-butil.js"></script>
        <script src="_content/Bit.BlazorUI/scripts/bit.blazorui.js"></script>
        <script src="_content/Boilerplate.Client.Core/scripts/app.js"></script>
        <script src="_content/Bit.BlazorUI.Extras/scripts/bit.blazorui.extras.js"></script>
        """, [2, 3]);

    public static readonly GuideExcerpt Telemetry = new(AppRazorFile, """
        @* And Belemetry has to be watching before blazor.web.js, so a crash while the app boots still gets reported. *@
        <Bit.Belemetry.BelemetryScript />
        """, [2]);


    public static readonly GuideExcerpt RenderModeChoice = new(AppRazorFile, """
        @{
            var noPrerender = HttpContext.Request.Query["no-prerender"].Count > 0;
            var renderMode = noPrerender ? serverWebSettings.WebAppRender.NoPrerenderRenderMode : serverWebSettings.WebAppRender.RenderMode;
            if (HttpContext.AcceptsInteractiveRouting() is false)
            {
                renderMode = null;
            }
            // Nothing of the page is produced on the server, so the scripts are the only thing that can ever fill it in.
            var noPrerenderedContent = renderMode is not null && (serverWebSettings.WebAppRender.PrerenderEnabled is false || noPrerender);
        }
        """, [3, 4, 6, 9]);

    /// <summary>The mode every deployed environment runs: Blazor Auto, or WebAssembly, which the offline database needs.</summary>
    //#if (offlineDb == true)
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string DeployedBlazorMode = "BlazorWebAssembly";
    public const string DeployedBlazorModeName = "Blazor WebAssembly";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#else
    public const string DeployedBlazorMode = "BlazorAuto";
    public const string DeployedBlazorModeName = "Blazor Auto";
    //#endif

    public static readonly GuideExcerpt WebAppRender = new(AppSettingsFile, $$"""
        "WebAppRender": {
            "BlazorMode": "{{DeployedBlazorMode}}",
            "PrerenderEnabled": {{(PrerenderShipsOn ? "true" : "false")}},
            "PrerenderEnabled_Comment": "for apps with Prerender enabled, follow the instructions in the Client.Web/wwwroot/service-worker.published.js file"
        }
        """, [2, 3]);

    public static readonly GuideExcerpt DevWebAppRender = new(DevAppSettingsFile, """
        "WebAppRender": {
            "BlazorMode": "BlazorServer"
        }
        """, [2]);

    public static readonly GuideExcerpt RenderModes = new(ServerWebSettingsFile, """
        private IComponentRenderMode? GetRenderMode(bool prerenderEnabled) => EffectiveBlazorMode switch
        {
            BlazorWebAppMode.BlazorAuto => new InteractiveAutoRenderMode(prerenderEnabled),
            BlazorWebAppMode.BlazorWebAssembly => new InteractiveWebAssemblyRenderMode(prerenderEnabled),
            BlazorWebAppMode.BlazorServer => new InteractiveServerRenderMode(prerenderEnabled),
            BlazorWebAppMode.BlazorSsr => null,
            _ => throw new NotImplementedException(),
        };
        """, [3, 4, 5, 6]);

    public static readonly GuideExcerpt LaunchProfile = new(LaunchSettingsFile, """
        "Boilerplate.Server.Web-BlazorWebAssembly": {
            "commandName": "Project",
            "environmentVariables": {
                "ASPNETCORE_ENVIRONMENT": "Development",
                "WebAppRender:BlazorMode": "BlazorWebAssembly"
            }
        }
        """, [5]);

    public static readonly GuideExcerpt LoadingAndRoutes = new(AppRazorFile, """
        @if (noPrerenderedContent)
        {
            <LoadingComponent @rendermode="null" />
        }

        <Routes @rendermode=renderMode Layout="@(renderMode is null ? typeof(SsrLayout) : null)" />
        """, [1, 3, 6]);

    public static readonly GuideExcerpt CrawlerScripts = new(AppRazorFile, """
        @if ((HttpContext.Request.IsLightHouseRequest() || HttpContext.Request.IsCrawlerClient()) is false || noPrerenderedContent)
        {
            <Script Src="_framework/bit.blazor.web.es2019.js" autostart="false"></Script>
            // ...
            <Script Src="_content/Bit.Bswup/bit-bswup.js" sw="@serviceWorkerUrl" blazorScript="_framework/bit.blazor.web.es2019.js" updateInterval="60" updateOnVisibility="true"></Script>
            // ...
        }
        """, [1, 5]);


    public static readonly GuideExcerpt PublishedWorker = new(ClientWebProjectFile, """
        <ServiceWorker Include="wwwroot\service-worker.js" PublishedContent="wwwroot\service-worker.published.js" />
        """, [1]);

    public static readonly GuideExcerpt WorkerModeLines = new(ServiceWorkerFile, $$"""
        {{CommentUnlessDefault("FullOffline")}}self.mode = 'FullOffline'; // Traditional PWA app that **first** downloads all assets and **then** runs the app.

        {{CommentUnlessDefault("NoPrerender")}}self.mode = 'NoPrerender'; // Modern PWA app that **starts immediately** and lazy-loads assets as needed.

        // self.mode = 'InitialPrerender'; // If pre-rendering is enabled in the `Server.Web` configuration, this mode fetches the site's document only on the first load of the app.

        {{CommentUnlessDefault("AlwaysPrerender")}}self.mode = 'AlwaysPrerender'; // If pre-rendering is enabled in the Server.Web configuration, this mode fetches the site's document on every load of the app.

        self.enableCacheControl = false; // false means origin's cache headers are respected, true means service worker would manage the cache headers.

        self.importScripts('_content/Bit.Bswup/bit-bswup.sw.js');
        """, [ShipsWith("FullOffline") ? 1 : ShipsWith("AlwaysPrerender") ? 7 : 3, 11]);

    private static bool ShipsWith(string mode) => mode == DefaultWorkerMode;

    private static string CommentUnlessDefault(string mode) => ShipsWith(mode) ? "" : "// ";

    public static readonly GuideExcerpt AssetLists = new(ServiceWorkerFile, """
        // One worker serves two hosts: Server.Web's App.razor registers it as service-worker.js?host=server-web-project, the standalone
        // app's index.html without the query. Each host serves assets the other does not, and caching those would only 404.
        const isServerHosted = new URL(self.location.href).searchParams.get('host') === 'server-web-project';

        self.assetsInclude = [];
        self.assetsExclude = [
            /bit\.blazorui\.fluent\.css$/,
            /bit\.blazorui\.fluent-dark\.css$/,
            /bit\.blazorui\.fluent-light\.css$/,

            // country flags
            /_content\/Bit\.BlazorUI\.Extras\/flags/,
            /_content\/Bit\.BlazorUI\.Assets\/flags/,

            // Host configuration, not app assets: the host consumes them and answers 404, which stalls the offline install.
            /staticwebapp\.config\.json$/,
            /_headers$/,

            // The standalone app's css bundle; Server.Web serves that css inside its own bundle below instead.
            ...(isServerHosted ? [/Boilerplate\.Client\.Web\.styles\.css$/, /^_framework\/blazor\.webassembly\.js$/] : [])
        ];
        """, [3, 5, 6, 12, 13]);

    public static readonly GuideExcerpt ExternalAssets = new(ServiceWorkerFile, """
        self.externalAssets = [
            {
                "url": "/"
            },
            ...(isServerHosted ? [
                {
                    url: "_framework/bit.blazor.web.es2019.js"
                },
                {
                    "url": "Boilerplate.Server.Web.styles.css"
                },
                {
                    "url": "Boilerplate.Client.Web.bundle.scp.css"
                }
            ] : [])
        ];
        """, [3]);

    public static readonly GuideExcerpt ServerHandled = new(ServiceWorkerFile, """
        self.serverHandledUrls = [
            /\/api\//,
            /\/odata\//,
            /\/core\//,
            /\/healthchecks-ui/,
            /\/bitfabric\//,
            /\/health/,
            /\/alive/,
            /\/swagger/,
            /\/scalar/,
            /\/signin-/,
            /\/oauth\//,
            /\/.well-known/,
            /\/sitemap.xml/,
            /\/sitemap_index.xml/,
            /\/llms.txt/,
            /\/web-interop-app.html/
        ];
        """, [2, 3, 12]);

    public static readonly GuideExcerpt UpdateWhenAway = new(BswupScriptFile, """
        bswup.skipWaiting(); // If update is downloaded, activate it now while the app is not started yet.

        // ...
        const awayFor = hiddenAt === null ? 0 : Date.now() - hiddenAt;

        // Short switches away - another tab for a moment, a notification - are not "away". Reloading on those is the
        // interruption this whole policy exists to avoid.
        if (awayFor < 2 * 60 * 1000) return;

        // autoReload: the user has been gone long enough that reloading costs them nothing they were looking at.
        App.tryUpdatePwa(true);
        """, [1, 8, 11]);

    //#if (notification == true)
    public static readonly GuideExcerpt Push = new(ServiceWorkerFile, """
        self.addEventListener('push', function (event) {

            const eventData = event.data.json();

            event.waitUntil(self.registration.showNotification(eventData.title, {

                data: eventData.data,
                body: eventData.message,
                icon: '/images/icons/bit-icon-512.png'

            }));

        });
        """, [1, 5, 7, 8, 9]);

    public static readonly GuideExcerpt NotificationClick = new(ServiceWorkerFile, """
        self.addEventListener('notificationclick', function (event) {
            event.notification.close();
            const pageUrl = event.notification.data?.pageUrl;
            if (pageUrl != null && isAppRelativeUrl(pageUrl)) {
                event.waitUntil(
                    clients
                        .matchAll({
                            type: 'window',
                            includeUncontrolled: true,
                        })
                        .then((clientList) => {
                            for (const client of clientList) {
                                if (!client.focus || !client.postMessage) continue;
                                client.postMessage({ key: 'PUBLISH_MESSAGE', message: 'NAVIGATE_TO', payload: pageUrl });
                                return client.focus();
                            }
                            return clients.openWindow(pageUrl);
                        })
                );
            }
        });
        """, [4, 14, 15, 17]);
    //#endif

    public static readonly BoardSource[] Sources =
    [
        new(AppRazorFile),
        new(WebIndexFile),
        new(MauiIndexFile),
        new(WorkbenchAppFile),
        new(RoutesFile),
        new(AppSettingsFile),
        new(DevAppSettingsFile),
        new(ServerWebSettingsFile),
        new(MiddlewaresFile),
        new(LaunchSettingsFile),
        new(SsrLayoutFile),
        new(PrerenderStateFile),
        new(ServiceWorkerFile),
        new(DevServiceWorkerFile),
        new(ClientWebProjectFile),
        new(BswupScriptFile),
        //#if (offlineDb != true)
        new(AppClientCoordinatorFile),
        new("PerformanceLongAnimationFrameTiming, MDN", "https://developer.mozilla.org/en-US/docs/Web/API/PerformanceLongAnimationFrameTiming", "2026-12-13"),
        //#endif
        new("bit Bswup", "https://bitplatform.dev/bswup"),
        new("Ask your own question", "https://bitplatform.dev/ask")
    ];
}
