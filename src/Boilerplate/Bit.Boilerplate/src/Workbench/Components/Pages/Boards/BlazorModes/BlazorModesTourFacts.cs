//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.BlazorModes;

/// <summary>
/// How the app starts, runs and loads on each platform, stop by stop: its host pages, the Blazor mode, pre-rendering, the PWA
/// and its service worker, read from the code each stop points at, in the template's conditions of what each part describes.
/// </summary>
public static class BlazorModesTourFacts
{
    public static readonly GuideStop Hosts = new("hosts", "Host pages", BitIconName.FileHTML, "Three host pages start the app",
        "One host page per way the app runs; a change to one usually belongs in the others.",
        [
            new GuideText("Before Blazor draws anything, the browser or the app's WebView loads a host page: its head tags, the stylesheets, and the scripts that start Blazor. The project has one per way it runs:"),
            new GuideVisual(BlazorModesVisuals.Hosts),
            new GuideTable(["", "App.razor", "The index.html files"],
            [
                ["Written in", "Razor, run on the server for each request", "plain HTML, served as it is"],
                ["Knows", "`HttpContext` and the server's settings", "nothing of the server"],
                ["Render mode", "picked per request, from `WebAppRender` (stop 2)", "fixed: WebAssembly, or Hybrid's WebView"],
                ["Loading screen", "`LoadingComponent`, only when nothing is pre-rendered (stop 3)", "its markup and CSS copied in, as Razor can't run before Blazor starts"],
                ["Telemetry", "`<BelemetryScript />` in the head, watching from the first moment", "`<BelemetryInitializer />` in Client.Core's `Routes.razor`, once Blazor runs"]
            ]),
            new GuideCode(BlazorModesFacts.Telemetry),
            new GuideCallout(true, "Keep them in step", "A stylesheet, a script, a meta tag or a change to the app's container added to one host page usually belongs in the others, or that host runs without it. Each starts with a `[mirror]` comment naming the rest: open every file it names. That includes the Workbench's own `App.razor`, so the pages you design there load what the app loads."),
            new GuideCode(BlazorModesFacts.Mirror),
            new GuideText("What they share, here as Client.Web's `index.html` has it:"),
            new GuideCode(BlazorModesFacts.CommonHead),
            new GuideList(
            [
                "`theme-color` colors the browser's bar and an installed app's title bar, in light and dark; `bit-theme-color-meta` keeps it on the live background as the theme or the accent color changes.",
                "The icon, the Apple touch icon and `manifest.json` make the app installable (stop 4).",
                "bit BlazorUI's stylesheets, then the theme's own where it has one, then the app's `app.css`.",
                //#if (captcha == "reCaptcha")
                "`preconnect` to `www.google.com` and `www.gstatic.com` opens reCAPTCHA's connections before it's needed.",
                //#endif
                //#if (signalR == true)
                "bit BlazorUI AI's stylesheet and script, for the AI chat.",
                //#endif
                "The viewport tag lets the app reach under a phone's notch (`viewport-fit=cover`)."
            ]),
            new GuideCode(BlazorModesFacts.CommonScripts),
            new GuideText("Blazor's script waits (`autostart=\"false\"`): on the web, bit Bswup starts it once the service worker is ready (stop 4). Then bit Butil, bit BlazorUI, and `app.js`, built from Client.Core's TypeScript. The Hybrid apps load `bit.blazor.webview.es2019.js` and no service worker; the Windows and Linux apps use Client.Maui's `index.html` too.")
        ],
        new("script", "You add an analytics script to App.razor. It runs on the website, but not in the Android app nor the standalone WebAssembly app. Why?",
        [
            new("index", "They start from their own index.html, which doesn't have it", true, "App.razor is only Server.Web's host page; the [mirror] comment names the index.html files to change too."),
            new("blocked", "Those apps block third-party scripts", false, "They load any script their index.html names; it just isn't there."),
            new("restart", "Hot reload missed it; restart them", false, "Restarting doesn't add a tag to the index.html files: App.razor isn't their page.")
        ]));

    public static readonly GuideStop Mode = new("mode", "Blazor mode", BitIconName.Settings, "One setting picks the Blazor mode",
        "WebAppRender.BlazorMode decides where the web app's UI runs: on the server, in the browser, or the server first.",
        [
            new GuideText(BlazorModesFacts.AppSettingsNote),
            new GuideCode(BlazorModesFacts.WebAppRender),
            new GuideText("`ServerWebSettings` turns `BlazorMode` into the render mode `App.razor` gives the whole app:"),
            new GuideCode(BlazorModesFacts.RenderModes),
            new GuideText("`BlazorMode` takes the first four values below; the last two rows aren't values of it but the other host pages of stop 1."),
            new GuideTable(["Mode", "Where the UI runs", "Offline", "Use it for"],
            [
                ["`BlazorServer`", "on the server; each click goes over a live SignalR connection", "no", "development, where the project runs it"],
                ["`BlazorWebAssembly`", "in the browser, on .NET's WebAssembly runtime", "yes, with the service worker", "deploying an app that works offline, on data it keeps in the browser"],
                //#if (offlineDb != true)
                ["`BlazorAuto`", "on the server on a first visit; in the browser on later ones, once it has the WebAssembly files, on a device fast enough for it (below)", "only once it has moved to the browser", "deploying: a first visit drawn at once by the server, the later ones in the browser where the device can take it"],
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                ["`BlazorAuto`", "on the server until the browser has the WebAssembly files, then in the browser", "only once it has moved to the browser", "deploying: the first visit drawn at once by the server, the next ones in the browser"],
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
                ["`BlazorSsr`", "on the server, as plain HTML with no interactivity", "no", "content alone: every page uses `SsrLayout`, with no header, nav or menu"],
                ["WebAssembly standalone", "in the browser, from Client.Web's `index.html` on any static host", "yes, with the service worker", "production on the web, with no .NET web server"],
                ["Blazor Hybrid", "in the app, drawn in a WebView", "its files are on the device", "the Android, iOS, Windows, macOS and Linux apps"]
            ]),
            //#if (offlineDb != true)
            new GuideText("Blazor Auto doesn't move every device to the browser. Starting .NET's WebAssembly runtime takes processing power a low-end phone may not have, and there the server draws the app faster. So each visit, wherever it runs, `AppClientCoordinator` adds up how long the page's scripts kept the browser busy while it started, from the browser's long animation frames: 50 ms or more marks the device to stay on Blazor Server, less clears the mark."),
            new GuideVisual(BlazorModesVisuals.AutoVisits),
            new GuideText("One slow start isn't a verdict: at that moment the phone may have been busy with another app. So every visit measures again, and a device measured fast moves to the browser on its next visit. Meanwhile Auto keeps downloading the WebAssembly files on a device it keeps on the server, so they are there when it moves."),
            new GuideCode(BlazorModesFacts.SlowDevice),
            new GuideText("Auto runs a visit in the browser when the browser already holds the WebAssembly files, which it records under `blazor-resource-hash` keys in local storage. On a marked device, `App.razor` sets those keys aside before Blazor starts, under the same names with `.bak`, so Auto picks the server again:"),
            new GuideCode(BlazorModesFacts.StayOnServer),
            new GuideText("When a circuit can't start, the error card's Reload puts them back and removes the mark, so the load it asks for runs in the browser, since WebAssembly needs no circuit. That visit measures the device again and marks it once more if it is still too slow. A browser with no such keys has never downloaded the WebAssembly app, and the Reload only reloads."),
            new GuideCallout(false, "Only Chromium measures", "Long animation frames are Chromium's: in Chrome, Edge and the Android browsers built on it. Firefox and Safari report none, so a device there is never marked and moves to the browser on its second visit."),
            //#endif
            new GuideText("The demos run Blazor Auto at [todo.bitfabric.co](https://todo.bitfabric.co/), [adminpanel.bitfabric.co](https://adminpanel.bitfabric.co/dashboard) and [sales.bitfabric.co](https://sales.bitfabric.co/)."),
            new GuideCallout(false, "What to run in production", $"`{BlazorModesFacts.DeployedBlazorMode}`, as `appsettings.json` has it, or WebAssembly standalone on a static host; Blazor Hybrid for the native apps."),
            //#if (aspire == true)
            new GuideText("The WebAssembly app runs on the interpreter. `cd-template.yml` carries a commented step that compiles it ahead of time: `bit aot-profile` runs Client.Web in a headless browser, follows the app's links to every page they reach, and lists the methods that ran, and the build compiles those (`WasmAotProfilePath`) while the rest stay on the interpreter. What runs in the browser then runs compiled, faster than on the interpreter, for a bigger download."),
            //#endif
            new GuideText($"Development differs on purpose: `appsettings.Development.json` sets `BlazorServer`, so an edit shows with hot reload and no WebAssembly build, while every other environment runs `{BlazorModesFacts.DeployedBlazorMode}`."),
            new GuideCode(BlazorModesFacts.DevWebAppRender),
            new GuideList(
            [
                "To try WebAssembly locally, run Server.Web's `Boilerplate.Server.Web-BlazorWebAssembly` launch profile, which sets the mode itself.",
                "In Visual Studio, `Boilerplate.slnx`'s `DebugBlazorServer` configuration forces Blazor Server whatever the settings say, and skips building Client.Web, the native apps and the tests.",
                "One page can be static in any mode: `@attribute [ExcludeFromInteractiveRouting]` makes `App.razor` give it no render mode, and `SsrLayout` replaces `MainLayout`. No page of the template uses it yet."
            ]),
            new GuideCode(BlazorModesFacts.LaunchProfile),
            //#if (signalR == true && api == "Integrated")
            new GuideCallout(true, "Azure SignalR needs WebAssembly", "With `Azure:SignalR:ConnectionString` set, the app refuses to start in any mode but `BlazorWebAssembly`: Azure would carry every Blazor Server circuit's messages, at a cost. Set `BlazorMode` to `BlazorWebAssembly` there, or make the project with the standalone api, where Server.Web only renders pages and the api runs on its own."),
            //#endif
        ],
        new("dev", $"appsettings.json says {BlazorModesFacts.DeployedBlazorMode}, yet locally the app runs on Blazor Server. Why?",
        [
            new("devsettings", "appsettings.Development.json sets BlazorServer", true, "It overrides appsettings.json in Development, so an edit shows with hot reload."),
            new("prerender", "PrerenderEnabled is false, which falls back to Blazor Server", false, "Pre-rendering only decides whether the server sends the page's HTML first; the mode stays."),
            new("worker", "The service worker still serves an older build", false, "In development the service worker caches nothing (stop 4).")
        ]));

    public static readonly GuideStop Prerender = new("prerender", "Pre-rendering", BitIconName.Rocket, "Pre-rendering: the page's HTML first",
        "With PrerenderEnabled, the server sends each page's HTML before Blazor starts: content at once, and pages search engines can read.",
        [
            new GuideText($"Pre-rendering means the server renders the page and sends its HTML, then Blazor takes the page over in the browser. The reader sees content while the runtime loads, and search engines and link previews read the whole page. {BlazorModesFacts.PrerenderDefault}"),
            new GuideVisual(BlazorModesVisuals.FirstLoad),
            new GuideText("`App.razor` works it out for each request: the render mode, and whether anything of the page is produced on the server:"),
            new GuideCode(BlazorModesFacts.RenderModeChoice),
            new GuideCode(BlazorModesFacts.LoadingAndRoutes),
            new GuideList(
                "Off, the server sends `LoadingComponent` and a plain `<title>`; the page's own title and meta tags come once Blazor runs.",
                "Off, the server never runs a page itself, so it doesn't check sign-in on a page's address; the page checks it in the browser, as it always does.",
                "`?no-prerender` in the address skips pre-rendering for that request and keeps the configured mode; the service worker asks for the app's shell this way (stop 5).",
                "Pre-rendering streams a page in as its data arrives, except to crawlers and in responses headed for a cache, which need it whole."),
            new GuideText("Crawlers and Lighthouse get the pre-rendered HTML without the scripts: it's all they read, and the scripts would only cost a benchmark its score. When nothing was pre-rendered they get the scripts, as those are the only way to fill the page; a crawler that doesn't run them reads the loading screen:"),
            new GuideCode(BlazorModesFacts.CrawlerScripts),
            new GuideText("Data the page reads while it's pre-rendered goes to the browser with the HTML, so Blazor doesn't read it again when it starts. The project's api clients, `IAppController` (the API controllers and OData board, `/boards/api-odata`), do that for you; anything else goes through `IPrerenderStateService.GetValue`. While pre-rendering, `InPrerenderSession` is true: skip what needs the browser."),
            new GuideCallout(true, "Turning it on? Change the service worker too", "`PrerenderEnabled_Comment` points at `service-worker.published.js`: in `NoPrerender` and `FullOffline` it serves an installed user the shell with no pre-rendered page. Switch it to `InitialPrerender` or `AlwaysPrerender` (stop 5). Response caching (the Response caching board, `/boards/response-caching`) cuts what pre-rendering costs the server.")
        ],
        new("seo", "Pre-rendering is off. Google lists your product page as an empty page with a spinner. Why?",
        [
            new("loading", "The server sent only the loading screen; scripts draw the content", true, "With PrerenderEnabled false, the first HTML has nothing of the page, and that's what a crawler reads."),
            new("server", "Crawlers can't run WebAssembly; Blazor Server would fix it", false, "Blazor Server needs scripts and a live connection too; a crawler needs the HTML pre-rendering sends."),
            new("cache", "The service worker gave the crawler a cached shell", false, "A crawler doesn't install the service worker: the server itself sent no content.")
        ]));

    public static readonly GuideStop Pwa = new("pwa", "PWA", BitIconName.Download, "Every web mode is a PWA",
        "Installable, cached and kept up to date by bit Bswup, in Blazor Server, WebAssembly and Auto; offline only on WebAssembly.",
        [
            new GuideText("Both web hosts register a service worker: a script the browser runs beside the app, which can answer its requests. bit Bswup runs it: it caches the app's files, finds new versions and starts Blazor. The Hybrid apps have none, as their files are on the device."),
            new GuideList(
            [
                "Installable on a desktop or a phone, or added to the home screen, from `manifest.json` and its icons.",
                "A window of its own, without the browser's bars.",
                "Faster loads after the first, from the worker's cache.",
                //#if (notification == true)
                "Push notifications, even with the app closed (stop 7).",
                //#endif
                "Offline needs the UI in the browser: Blazor WebAssembly and WebAssembly standalone. Blazor Server always needs the server, and Auto does until it has moved to the browser."
            ]),
            new GuideCallout(false, "Background sync isn't set up", "Browsers let a PWA sync data once the connection returns, but nothing in the project registers it."),
            new GuideText("Development runs another worker: `service-worker.js` caches nothing and always goes to the network, so every change shows on the next load. Publishing swaps in `service-worker.published.js`, the one stops 5 and 6 are about:"),
            new GuideCode(BlazorModesFacts.PublishedWorker),
            new GuideCallout(true, "Edit the worker that ships", "A setting in `service-worker.js` never reaches users: how the app is cached and loaded is set in `service-worker.published.js`."),
            new GuideText("The host pages ask bit Bswup to look for a new version every 60 seconds and whenever the tab comes back (`updateInterval`, `updateOnVisibility`). A version downloaded before the app started is applied at once; after that, Client.Core's `bswup.ts` waits until the user has been away two minutes with nothing typed on the page, so the app never reloads under them:"),
            new GuideCode(BlazorModesFacts.UpdateWhenAway),
            new GuideText("A version users must install is the Force update board's (`/boards/force-update`).")
        ],
        new("offline", "A Blazor Server deployment loses its network. What can the installed app still do?",
        [
            new("nothing", "Show nothing new: every render happens on the server", true, "The cache holds files; Blazor Server needs its connection to draw each change. Offline takes WebAssembly."),
            new("visited", "Show the pages it visited, from the cache", false, "Cached files don't help when the server draws every page."),
            new("all", "Run fully: it's installed", false, "Installing adds a window and an icon; it doesn't move the UI to the device.")
        ]));

    public static readonly GuideStop WorkerModes = new("worker-modes", "Worker modes", BitIconName.Sync, "Four ways the worker loads the app",
        "self.mode decides whether it downloads everything first, and whether it shows pre-rendered HTML never, once or on every load.",
        [
            new GuideText($"`service-worker.published.js` picks one of bit Bswup's four modes, each a preset of its settings; the project ships with `{BlazorModesFacts.DefaultWorkerMode}`. Every setting goes before the line that imports Bswup's engine, which reads them as it loads:"),
            new GuideCode(BlazorModesFacts.WorkerModeLines),
            new GuideVisual(BlazorModesVisuals.WorkerModes),
            new GuideList(
                "`FullOffline` guarantees offline use: no page breaks when the network drops mid-way, and every load after the first is as fast. It costs a long first load, with every file downloaded while the user waits. Choose it when the app must work with no network: field service, medical apps, data the app keeps on the device.",
                "`NoPrerender` starts at once and downloads little. A page whose files weren't fetched yet breaks if the network drops. Choose it when the app needs the network anyway and the PWA is there for install and push: admin panels, internal tools.",
                "`InitialPrerender` shows a new visitor content at once and lets search engines read it, then leaves the server alone on later visits. Choose it for public apps whose first impression matters.",
                "`AlwaysPrerender` fetches the pre-rendered page on every load: the WebAssembly runtime can take a while on low-end phones, so a refresh or a new page shows the server's HTML meanwhile. It costs a pre-render on every load, which response caching cuts down."),
            new GuideCallout(true, "Match it to PrerenderEnabled", "`FullOffline` and `NoPrerender` go with pre-rendering off. With `PrerenderEnabled: true`, choose `InitialPrerender` or `AlwaysPrerender`, or an installed user gets the shell without the pre-rendered page."),
            new GuideCallout(false, "Under Blazor Server and Auto", "The mode holds there too. A page with a Server or Auto component holds the ticket its circuit starts with, which ASP.NET Core lets live 5 minutes after the page is rendered. The app's tickets never expire (`NonExpiringCircuitTickets` in Server.Web), so a page the worker kept starts its circuit however old it is."),
            new GuideText("Try each on its demo: [FullOffline](https://todo-offline.bitfabric.co/offline-todo), [NoPrerender](https://adminpanel.bitfabric.co/dashboard), [InitialPrerender](https://todo.bitfabric.co/), [AlwaysPrerender](https://sales.bitfabric.co/).")
        ],
        new("switch", "You turn PrerenderEnabled on for SEO. What else do you change?",
        [
            new("mode", "self.mode in service-worker.published.js, to InitialPrerender or AlwaysPrerender", true, "NoPrerender and FullOffline would keep serving installed users the shell with no pre-rendered page."),
            new("nothing", "Nothing: the service worker reads appsettings.json", false, "It's a script in the browser; it never sees the server's settings."),
            new("dev", "self.mode in service-worker.js", false, "That's the development worker, which never ships.")
        ]));

    public static readonly GuideStop Caching = new("caching", "What it caches", BitIconName.Database, "What the worker caches, and what it leaves to the server",
        "Lists in the published worker name the files it skips, the ones it adds, and the requests only the server answers.",
        [
            new GuideText("The worker caches the files the build lists in `service-worker-assets.js`, minus what you exclude. One worker serves both web hosts: `App.razor` registers it with `?host=server-web-project` and the standalone `index.html` without, so each caches only the files its host serves:"),
            new GuideCode(BlazorModesFacts.AssetLists),
            new GuideList(
                "`assetsExclude` keeps big files no one needs offline out of the cache: the other Fluent themes' stylesheets, and the country flags, hundreds of images in bit BlazorUI Extras and thousands more in Assets' image sets.",
                "It also skips the hosts' own configuration, `staticwebapp.config.json` and `_headers`, which a host answers with a 404 that would stall an offline install.",
                "`assetsInclude` adds files back, and an exclude always wins over it. Each entry is a regular expression, or a string matched anywhere in the address.",
                "Review the lists against what your users need offline: a big library only some pages use is one to exclude."),
            new GuideText("`externalAssets` are files the build doesn't list, cached on their own: the app's shell (`/`), and on Server.Web its Blazor script and its CSS bundles."),
            new GuideCode(BlazorModesFacts.ExternalAssets),
            new GuideText("Any other navigation gets the cached app shell, and the app's router draws the page. `serverHandledUrls` are requests the worker never answers; they go straight to the server, so no cached response outlives its data:"),
            new GuideCode(BlazorModesFacts.ServerHandled),
            new GuideList(
            [
                "the api (`/api/`, `/odata/`, `/core/`), the health checks' dashboard, the health endpoints `/health` and `/alive`, and what bit Fabric reads (`/bitfabric/`);",
                "the api's documentation (`/swagger`, `/scalar`), the external sign-in callbacks (`/signin-*`) and OAuth (`/oauth/`);",
                "what the server writes: `/.well-known`, the sitemaps, `llms.txt` and `web-interop-app.html`.",
                //#if (module == "Sales")
                "With the Sales module, `/products.xml` too.",
                //#endif
            ]),
            new GuideCallout(false, "enableCacheControl", "`false`, the default, keeps your server's cache headers on the files; `true` has the worker fetch them with `no-store` and `no-cache`.")
        ],
        new("export", "You add an /export/report.csv endpoint to Server.Web. In the installed app, its link shows the app's not-found page. Why?",
        [
            new("shell", "The worker answered with the app's shell: add /\\/export\\// to serverHandledUrls", true, "A navigation it doesn't hand to the server gets the cached app, whose router has no such page."),
            new("anonymous", "The endpoint needs [AllowAnonymous]", false, "A refused request would answer 401, not the app's not-found page."),
            new("exclude", "Add it to assetsExclude", false, "That keeps files out of the cache; the worker would still answer the navigation itself.")
        ]));

    //#if (notification == true)
    public static readonly GuideStop Push = new("push", "Push", BitIconName.Ringer, "Push notifications, even with the app closed",
        "The worker shows the server's notifications and opens the page each one points to.",
        [
            new GuideCode(BlazorModesFacts.Push),
            new GuideTable(["Step", "What happens"],
            [
                ["1", "The server sends a push to the browser's push service."],
                ["2", "The worker wakes on its `push` event, even with the app closed."],
                ["3", "It shows the notification: its title, message and the app's icon."],
                ["4", "A tap closes it and, when it carries a `pageUrl`, takes the user there."]
            ]),
            new GuideCode(BlazorModesFacts.NotificationClick),
            new GuideList(
                "An open window of the app gets a `NAVIGATE_TO` message and focus, so it navigates in place; with none open, a new window opens at the page. The Messaging board (`/boards/messaging`) has how the app handles that message.",
                "Only an address inside the app's own scope is followed (`isAppRelativeUrl`): a notification can't send the user to another site.",
                "Both workers have these handlers, so push works in development too; a change to one goes in the other (`[mirror]`).")
        ],
        new("url", "A notification carries the pageUrl https://example.com/offer. The user taps it. What happens?",
        [
            new("closes", "The notification closes and nothing opens", true, "The worker follows only addresses inside the app's own scope."),
            new("opens", "A new window opens at example.com", false, "isAppRelativeUrl rejects it before any window is touched."),
            new("home", "The app opens at its home page", false, "With no pageUrl it may follow, the worker opens nothing.")
        ]));
    //#endif

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops =
    [
        Hosts,
        Mode,
        Prerender,
        Pwa,
        WorkerModes,
        Caching,
        //#if (notification == true)
        Push
        //#endif
    ];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.FileHTML, "Three host pages, App.razor and Client.Web's and Client.Maui's index.html: a change to one usually goes in the others."),
        new(BitIconName.Settings, $"WebAppRender.BlazorMode picks the web mode: {BlazorModesFacts.DeployedBlazorModeName} once deployed, Blazor Server in development; Hybrid for the native apps."),
        new(BitIconName.Rocket, "PrerenderEnabled sends each page's HTML first, for content at once and SEO; off, the user sees a loading screen."),
        new(BitIconName.Download, "Every web mode is a PWA through bit Bswup, offline only on WebAssembly; edit service-worker.published.js, the one that ships."),
        new(BitIconName.Sync, $"self.mode: FullOffline, NoPrerender, InitialPrerender or AlwaysPrerender, matched to PrerenderEnabled; {BlazorModesFacts.DefaultWorkerMode} by default."),
        new(BitIconName.Database, "assetsExclude, externalAssets and serverHandledUrls say what's cached and what only the server answers."),
        //#if (notification == true)
        new(BitIconName.Ringer, "The worker shows push notifications and opens their pageUrl, only inside the app.")
        //#endif
    ];
}
