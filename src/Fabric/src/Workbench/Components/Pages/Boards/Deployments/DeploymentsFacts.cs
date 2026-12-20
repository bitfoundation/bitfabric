namespace Bit.Fabric.Workbench.Components.Pages.Boards.Deployments;

/// <summary>One factor a deployment has or lacks, such as ".NET 11" or "Sentry".</summary>
public sealed record DeployFactor(string Key, string Label);

/// <summary>Factors of one kind, of which a deployment usually has one (its .NET) or any number (its features).</summary>
public sealed record DeployFactorGroup(string Title, string IconName, DeployFactor[] Factors);

/// <summary>
/// Something we deploy: a site, an api, a native app or a Workbench, with the keys of the factors it has. Its address links to
/// https://<Address>, or to <paramref name="Link"/> where that is set: a store page, an installer or a page that answers. A
/// site whose pages run in the browser too shows as two cards (DeploymentsFacts.Sides): <paramref name="Note"/> goes on its
/// server side's card and <paramref name="ClientNote"/> on its client side's.
/// </summary>
public sealed record Deployment(string Id, string Name, string Address, string IconName, string[] Factors, string? Note = null, string? Link = null, string? ClientNote = null);

/// <summary>Deployments of one owner: the template's demos, bit Fabric or bitplatform.</summary>
public sealed record DeploymentGroup(string Title, string Line, Deployment[] Items);

/// <summary>
/// What bitfoundation/bitfabric and bitfoundation/bitplatform deploy: their workflows, the template's defaults and the demos'
/// server's own settings.
/// </summary>
public static class DeploymentsFacts
{
    public const string ReadOn = "2026-12-12";

    // The sources not read again on ReadOn: the demo server's own settings and Microsoft Learn.
    private const string FirstReadOn = "2026-12-08";

    // The design system each demo is made with, read after ReadOn.
    private const string DesignSystemsReadOn = "2026-12-20";

    public static readonly DeployFactorGroup[] FactorGroups =
    [
        new("What it is", BitIconName.Devices3,
        [
            new("serverSide", "Server side"),
            new("clientSide", "Client side"),
            new("api", "API server"),
            new("static", "Static WebAssembly site"),
            new("landing", "Landing page"),
            new("workbench", "Workbench"),
            new("windows", "Windows app"),
            new("linux", "Linux app"),
            new("android", "Android app"),
            new("ios", "iOS app"),
        ]),
        new(".NET", BitIconName.Code,
        [
            new("net10", ".NET 10"),
            new("net11", ".NET 11"),
        ]),
        new("Blazor mode", BitIconName.BrowserTab,
        [
            new("auto", "Blazor Auto"),
            new("wasm", "WebAssembly"),
            new("server", "Blazor Server"),
            new("hybrid", "Blazor Hybrid"),
            new("prerender", "Prerendered"),
        ]),
        new("WebAssembly code", BitIconName.SpeedHigh,
        [
            new("interpreter", "Interpreter"),
            new("aot", "Profiled AOT"),
        ]),
        new("Runtime", BitIconName.ServerProcesses,
        [
            new("mono", "Mono"),
            new("coreclr", "CoreCLR"),
            new("nativeAot", "Native AOT"),
        ]),
        new("Desktop build", BitIconName.Build,
        [
            new("x64", "64-bit"),
            new("x86", "32-bit"),
            new("r2r", "ReadyToRun"),
            new("r2rComposite", "Composite ReadyToRun"),
        ]),
        new("Features", BitIconName.Puzzle,
        [
            new("appInsights", "App Insights"),
            new("sentry", "Sentry"),
            new("offlineDb", "offlineDb"),
            new("browserDb", "In-browser database"),
            new("mcp", "MCP server"),
            new("signalR", "SignalR"),
            new("redis", "Redis"),
            new("multitenant", "Multi-tenant"),
        ]),
        new("Module and sample", BitIconName.Package,
        [
            new("admin", "Admin module"),
            new("sales", "Sales module"),
            new("noModule", "No module"),
            new("sample", "Todo sample"),
        ]),
        new("Design system", BitIconName.Color,
        [
            new("fluent2", "Fluent 2"),
            new("material", "Material"),
            new("glass", "Glass"),
        ]),
        new("Where it runs", BitIconName.CloudUpload,
        [
            new("iis", "IIS"),
            new("swa", "Azure Static Web Apps"),
            new("compose", "bit Fabric's VM (Compose)"),
            new("r2", "Velopack feed on R2"),
            new("play", "Google Play internal"),
            new("testflight", "TestFlight"),
        ]),
    ];

    // What only the server side of a site has, and what only its client side has; the rest both share.
    private static readonly string[] serverSideOnly = ["coreclr", "prerender", "redis", "mcp"];
    private static readonly string[] clientSideOnly = ["mono", "interpreter", "aot", "offlineDb", "browserDb"];

    // A site whose pages run in the browser too - prerendered on CoreCLR by its server, then run on Mono in the browser - is
    // two cards: its server side and its client side, each with the factors that are its own.
    private static IEnumerable<Deployment> Sides(Deployment deployment)
    {
        if (deployment.Factors.Contains("web") is false)
        {
            yield return deployment;
            yield break;
        }

        string[] shared = [.. deployment.Factors.Where(factor => factor is not "web")];

        yield return deployment with
        {
            Id = $"{deployment.Id}-server",
            Name = $"{deployment.Name}, server side",
            IconName = BitIconName.ServerProcesses,
            Factors = ["serverSide", .. shared.Except(clientSideOnly)],
            ClientNote = null
        };

        yield return deployment with
        {
            Id = $"{deployment.Id}-client",
            Name = $"{deployment.Name}, client side",
            IconName = BitIconName.BrowserTab,
            Factors = ["clientSide", .. shared.Except(serverSideOnly)],
            Note = deployment.ClientNote,
            ClientNote = null
        };
    }

    private static readonly DeploymentGroup[] groups =
    [
        new("Template demos", "Made with bit new from bit Boilerplate on each cd-demos run, all on PostgreSQL.",
        [
            new("adminpanel-web", "AdminPanel", "adminpanel.bitfabric.co", BitIconName.Website,
                ["web", "net11", "auto", "prerender", "interpreter", "mono", "coreclr", "appInsights", "signalR", "multitenant", "admin", "fluent2", "iis"]),
            new("adminpanel-api", "AdminPanel api", "adminpanel-api.bitfabric.co", BitIconName.Server,
                ["api", "net11", "coreclr", "appInsights", "signalR", "multitenant", "admin", "iis"]),
            new("adminpanel-standalone", "AdminPanel standalone", "adminpanel-standalone.bitfabric.co", BitIconName.Globe,
                ["static", "clientSide", "net10", "wasm", "interpreter", "mono", "appInsights", "sentry", "signalR", "multitenant", "admin", "material", "swa"],
                "The browser runs everything."),
            new("adminpanel-windows", "AdminPanel for Windows", "Windows installer", BitIconName.WindowsLogo,
                ["windows", "net11", "hybrid", "coreclr", "x64", "r2rComposite", "appInsights", "signalR", "multitenant", "admin", "fluent2", "r2"],
                Link: "https://windows-adminpanel.bitfabric.co/AdminPanel.Client.Windows-win-Setup.exe"),
            new("adminpanel-linux", "AdminPanel for Linux", "AppImage", BitIconName.TVMonitor,
                ["linux", "net11", "hybrid", "coreclr", "x64", "r2r", "appInsights", "signalR", "multitenant", "admin", "fluent2", "r2"],
                "GTK 4 and WebKitGTK 6.0, through .NET MAUI's GTK 4 backend. Its download address isn't live yet.",
                Link: "https://linux-adminpanel.bitfabric.co/AdminPanel.Client.Linux.AppImage"),
            new("adminpanel-android", "AdminPanel for Android", "Google Play", BitIconName.CellPhone,
                ["android", "net11", "hybrid", "nativeAot", "appInsights", "signalR", "multitenant", "admin", "material", "play"],
                "On bit packages made for it, its first screen shows in about half the time. Its build puts back the app links Native AOT drops.",
                Link: "https://play.google.com/store/apps/details?id=com.bitplatform.AdminPanel.Template"),
            new("adminpanel-ios", "AdminPanel for iOS", "App Store", BitIconName.Phone,
                ["ios", "net11", "hybrid", "coreclr", "appInsights", "sentry", "signalR", "multitenant", "admin", "glass", "testflight"],
                Link: "https://apps.apple.com/app/bit-adminpanel/id6450611349"),
            new("sales-web", "Sales", "sales.bitfabric.co", BitIconName.Website,
                ["web", "net11", "auto", "prerender", "interpreter", "mono", "coreclr", "appInsights", "signalR", "multitenant", "sales", "fluent2", "iis"],
                "The web app and its api in one site."),
            new("sales-windows", "Sales for Windows", "Windows installer", BitIconName.WindowsLogo,
                ["windows", "net11", "hybrid", "coreclr", "x64", "r2rComposite", "appInsights", "signalR", "multitenant", "sales", "fluent2", "r2"],
                Link: "https://windows-sales.bitfabric.co/SalesModule.Client.Windows-win-Setup.exe"),
            new("todo-web", "Todo", "todo.bitfabric.co", BitIconName.Website,
                ["web", "net10", "auto", "prerender", "interpreter", "mono", "coreclr", "appInsights", "signalR", "noModule", "sample", "fluent2", "iis"]),
            new("todo-api", "Todo api", "todo-api.bitfabric.co", BitIconName.Server,
                ["api", "net10", "coreclr", "appInsights", "offlineDb", "signalR", "redis", "noModule", "sample", "iis"],
                "Built with offlineDb and Redis; the Todo web app is built without them."),
            new("todo-aot", "Todo AOT", "todo-aot.bitfabric.co", BitIconName.Globe,
                ["static", "clientSide", "net11", "wasm", "aot", "mono", "noModule", "sample", "fluent2", "swa"],
                "No SignalR. Compiled ahead of time from a bit aot-profile run."),
            new("todo-offline", "Todo offline", "todo-offline.bitfabric.co", BitIconName.Globe,
                ["static", "clientSide", "net11", "wasm", "interpreter", "mono", "appInsights", "offlineDb", "browserDb", "signalR", "noModule", "sample", "glass", "swa"],
                "Works fully offline: the data lives in the browser's own database."),
            new("todo-small", "Todo small", "todo-small.bitfabric.co", BitIconName.Globe,
                ["static", "clientSide", "net11", "wasm", "interpreter", "mono", "noModule", "sample", "fluent2", "swa"],
                "The smallest download: no SignalR, no Brouter."),
            new("todo-windows", "Todo for Windows", "Windows installer", BitIconName.WindowsLogo,
                ["windows", "net10", "hybrid", "coreclr", "x86", "appInsights", "signalR", "noModule", "sample", "fluent2", "r2"],
                "Its build keeps it 32-bit, without ReadyToRun.",
                Link: "https://windows-todo.bitfabric.co/TodoSample.Client.Windows-win-Setup.exe"),
            new("todo-android", "Todo for Android", "Google Play", BitIconName.CellPhone,
                ["android", "net10", "hybrid", "coreclr", "appInsights", "sentry", "signalR", "noModule", "sample", "material", "play"],
                "CoreCLR, which is still experimental on .NET 10 Android.",
                Link: "https://play.google.com/store/apps/details?id=com.bitplatform.Todo.Template"),
            new("todo-ios", "Todo for iOS", "App Store", BitIconName.Phone,
                ["ios", "net10", "hybrid", "mono", "appInsights", "sentry", "signalR", "noModule", "sample", "glass", "testflight"],
                "Mono with its interpreter, as .NET 10 builds iOS.",
                Link: "https://apps.apple.com/app/bit-todotemplate/id6450611072"),
            new("landingpage", "Landing page", "landingpage.bitfabric.co", BitIconName.Megaphone,
                ["web", "landing", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "noModule", "iis"],
                "WebAssembly in Production, prerendered by its server; Blazor Server in Development."),
            new("workbench-demo", "Workbench", "workbench.bitfabric.co", BitIconName.Design,
                ["workbench", "serverSide", "net11", "server", "prerender", "coreclr", "appInsights", "multitenant", "admin", "fluent2", "material", "glass", "iis"],
                "Blazor Server in Development and in Production. It shows every design system, Fluent 2 first."),
        ]),
        new("bit Fabric", "bit Fabric's own app in its Test and Production environments, on PostgreSQL and Redis.",
        [
            new("fabric-test-web", "Test web app", "test.bitfabric.co", BitIconName.Website,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "signalR", "redis", "multitenant", "noModule", "compose"],
                ClientNote: "On the interpreter, every visit in the browser."),
            new("fabric-test-api", "Test api", "api-test.bitfabric.co", BitIconName.Server,
                ["api", "net11", "coreclr", "appInsights", "signalR", "redis", "multitenant", "mcp", "noModule", "compose"]),
            new("fabric-test-workbench", "Test Workbench", "workbench-test.bitfabric.co", BitIconName.Design,
                ["workbench", "serverSide", "net11", "server", "prerender", "coreclr", "noModule", "compose"],
                "Blazor Server in Development and in Production."),
            new("fabric-test-windows", "Test Windows app", "Windows installer", BitIconName.WindowsLogo,
                ["windows", "net11", "hybrid", "coreclr", "x64", "r2rComposite", "appInsights", "signalR", "multitenant", "noModule", "r2"],
                "From its next build: today's 1.0.18-build.50 is 32-bit, without ReadyToRun.",
                Link: "https://windows-test.bitfabric.co/co.bitfabric.app.test-win-Setup.exe"),
            new("fabric-prod-web", "Production web app", "bitfabric.co", BitIconName.Website,
                ["web", "net11", "auto", "prerender", "interpreter", "mono", "coreclr", "appInsights", "signalR", "redis", "multitenant", "noModule", "compose"],
                ClientNote: "On the interpreter, for a smaller first download."),
            new("fabric-prod-api", "Production api", "api.bitfabric.co", BitIconName.Server,
                ["api", "net11", "coreclr", "appInsights", "signalR", "redis", "multitenant", "mcp", "noModule", "compose"],
                Link: "https://api.bitfabric.co/health"),
            new("fabric-prod-windows", "Production Windows app", "Windows installer", BitIconName.WindowsLogo,
                ["windows", "net11", "hybrid", "coreclr", "x64", "r2rComposite", "appInsights", "signalR", "multitenant", "noModule", "r2"],
                "From the next release: today's 1.0.18 is 32-bit, without ReadyToRun.",
                Link: "https://windows.bitfabric.co/co.bitfabric.app-win-Setup.exe"),
        ]),
        new("bitplatform", "bitplatform's sites, the BlazorUI demo's apps and every library's demo; the sites run on IIS behind Cloudflare.",
        [
            new("platform-website", "bitplatform website", "bitplatform.dev", BitIconName.Website,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "signalR", "iis"],
                "Its AI chat calls the libraries' MCP servers."),
            new("sales-website", "Sales website", "services.bitplatform.dev", BitIconName.Website,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "iis"]),
            new("blazorui-web", "BlazorUI demo", "blazorui.bitplatform.dev", BitIconName.Website,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "signalR", "mcp", "iis"],
                "Also the api of the BlazorUI demo's apps."),
            new("blazorui-windows", "BlazorUI demo for Windows", "Windows installer", BitIconName.WindowsLogo,
                ["windows", "net11", "hybrid", "coreclr", "x86", "r2rComposite", "appInsights", "signalR", "r2"],
                Link: "https://windows-components.bitplatform.dev/Bit.BlazorUI.Demo.Client.Windows-win-Setup.exe"),
            new("blazorui-android", "BlazorUI demo for Android", "Google Play", BitIconName.CellPhone,
                ["android", "net11", "hybrid", "coreclr", "appInsights", "sentry", "signalR", "play"],
                Link: "https://play.google.com/store/apps/details?id=com.bitplatform.BlazorUI.Demo"),
            new("blazorui-ios", "BlazorUI demo for iOS", "App Store", BitIconName.Phone,
                ["ios", "net11", "hybrid", "coreclr", "appInsights", "sentry", "signalR", "testflight"],
                Link: "https://apps.apple.com/app/bit-blazor-ui/id6450401404"),
            new("butil-demo", "Butil demo", "butil.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("bswup-demo", "Bswup demo", "bswup.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("brouter-demo", "Brouter demo", "brouter.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("bbscanner-demo", "BbScanner demo", "bbscanner.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "aot", "mono", "coreclr", "appInsights", "mcp", "iis"],
                ClientNote: "Compiled ahead of time from a bit aot-profile run."),
            new("bcrdt-demo", "Bcrdt demo", "bcrdt.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "browserDb", "signalR", "mcp", "iis"],
                ClientNote: "Its documents live in the browser's IndexedDB and sync over SignalR."),
            new("bdnd-demo", "Bdnd demo", "bdnd.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("belemetry-demo", "Belemetry demo", "belemetry.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("bevtools-demo", "BevTools demo", "bevtools.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "auto", "prerender", "interpreter", "mono", "coreclr", "appInsights", "iis"],
                "The only library demo without an MCP server."),
            new("bheadless-demo", "Bheadless demo", "bheadless.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("bink-demo", "Bink demo", "bink.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("blazedb-demo", "BlazeDb demo", "blazedb.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "interpreter", "mono", "coreclr", "appInsights", "browserDb", "mcp", "iis"],
                "Not prerendered.", ClientNote: "Its database lives in the browser."),
            new("blex-demo", "Blex demo", "blex.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("blow-demo", "Blow demo", "blow.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("bmage-demo", "Bmage demo", "bmage.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "aot", "mono", "coreclr", "appInsights", "mcp", "iis"],
                ClientNote: "Compiled ahead of time from a bit aot-profile run."),
            new("bmotion-demo", "Bmotion demo", "bmotion.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("bonboarding-demo", "Bonboarding demo", "bonboarding.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "auto", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("borm-demo", "Borm demo", "borm.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "mcp", "iis"]),
            new("bsqlite-demo", "Bsqlite demo", "bsqlite.bitplatform.dev", BitIconName.Library,
                ["web", "net11", "wasm", "prerender", "interpreter", "mono", "coreclr", "appInsights", "browserDb", "mcp", "iis"],
                ClientNote: "SQLite in the browser."),
        ]),
    ];

    // Declared after the groups it is made of, which a static field must be.
    public static readonly DeploymentGroup[] Groups = [.. groups.Select(group => group with { Items = [.. group.Items.SelectMany(Sides)] })];

    public static readonly BoardSource[] Sources =
    [
        new("bitfabric: cd-demo-adminpanel.yml, cd-demo-sales.yml, cd-demo-todo.yml, cd-demo-landingpage.yml and cd-demo-workbench.yml", "https://github.com/bitfoundation/bitfabric/tree/main/.github/workflows", ReadOn),
        new("bitfabric: the --theme each cd-demo-*.yml job passes to bit new, and bit Boilerplate's template.json, where Fluent 2 is the default", "https://github.com/bitfoundation/bitfabric/tree/main/.github/workflows", DesignSystemsReadOn),
        new("bitfabric: cd-fabric.yml", "https://github.com/bitfoundation/bitfabric/blob/main/.github/workflows/cd-fabric.yml", ReadOn),
        new("bit Boilerplate's template.json (option defaults), Client.Maui csproj (Android and iOS runtimes, Native AOT) and Client.Windows csproj (64-bit, composite ReadyToRun)", "https://github.com/bitfoundation/bitfabric/tree/main/src/Boilerplate/Bit.Boilerplate", ReadOn),
        new("bitplatform #15741, #15752 and #15757: the packages work in a Native AOT app", "https://github.com/bitfoundation/bitplatform/pull/15741", ReadOn),
        new("dotnet/android #14144: Native AOT drops the app links' autoVerify", "https://github.com/dotnet/android/issues/14144", ReadOn),
        new("The demo server's appsettings.json of each IIS site (BlazorMode and PrerenderEnabled only)", null, FirstReadOn),
        new("bitplatform: cd.*.yml, all.apps.cd.yml and the deploy-to-server action on develop", "https://github.com/bitfoundation/bitplatform/tree/develop/.github/workflows", ReadOn),
        new("bitplatform: the BlazorUI demo's projects and each library's Demo project (target framework, render mode, telemetry)", "https://github.com/bitfoundation/bitplatform/tree/develop/src", ReadOn),
        new("Microsoft Learn: What's new in .NET MAUI for .NET 11", "https://learn.microsoft.com/dotnet/maui/whats-new/dotnet-11", FirstReadOn),
        new("Microsoft Learn: What's new in the .NET 11 runtime (CoreCLR on WebAssembly is opt-in)", "https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/runtime#webassembly-improvements", FirstReadOn),
    ];
}
