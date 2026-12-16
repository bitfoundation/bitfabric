//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.DevTools;

/// <summary>
/// The app's in-app dev tools, bit BevTools, stop by stop, read from the code each stop points at, in the template's
/// conditions of what each part describes.
/// </summary>
public static class DevToolsTourFacts
{
    public static readonly GuideStop Why = new("why", "Why", BitIconName.Bug, "Developer tools inside the app",
        "BevTools runs in the app itself: in every environment, on every platform, phones included.",
        [
            new GuideText($"The app ships [bit BevTools]({DevToolsFacts.BevToolsGuideUrl}), developer tools for Blazor that run inside the app rather than in the browser: in Development, Staging and Production, on the web and in the Android, iOS, Windows, macOS and Linux apps."),
            new GuideText("On a phone, or in an installed app, the browser's own developer tools are out of reach: they need the device plugged into a developer's computer. BevTools is already there, on the user's own device, which makes it the first stop of a support session: ask the person who saw the problem to open it and send what it shows, before they reload or close the app, since what it holds lives in memory."),
            new GuideCallout(false, "Try it on a demo first", $"Open any app on [bitplatform.dev/demos]({DevToolsFacts.DemosUrl}), such as the Admin Panel or the Sales Dashboard. Tap 7 times on the empty space of its header, or press `Ctrl+Shift+D`. Look around: the App tab, then Logs, Errors, Network, Components and Runtime.")
        ],
        new("phone", "A tester's Android app misbehaves in Production. What do you ask them first?",
        [
            new("bevtools", "To open BevTools on their phone and send what it shows", true, "It's in the Production app on their device, and it holds what happened before they reload."),
            new("cable", "To bring the phone so you can attach the browser's developer tools", false, "That needs the phone at your desk, and what the app held is usually gone by the time it gets there; BevTools is on their device already."),
            new("dev", "To reproduce it in a Development build", false, "BevTools runs in Production too; there's no need to lose the device's state to see it.")
        ]));

    public static readonly GuideStop Opening = new("open", "Opening it", BitIconName.TouchPointer, "Every way in, one message",
        "Every way of opening BevTools publishes SHOW_DEV_TOOLS, which AppDevTools answers.",
        [
            new GuideVisual(DevToolsVisuals.Doors),
            new GuideText("Each one publishes `ClientAppMessages.SHOW_DEV_TOOLS` on the app's `PubSubService`, with an optional payload: a panel's id, then a space and a filter for that panel. `AppDevTools` sits in `MainLayout`, renders `<BevToolsLoaderPanel />`, where BevTools draws itself, and opens it on that panel, or on the App tab when none is given."),
            new GuideCode(DevToolsFacts.Spacer),
            new GuideList(
                "`DiagnosticSpacer` is the header's empty space, on the identity pages' header too. The taps needn't be quick: it counts to 7, then starts again.",
                "The error page's Diagnostic button brings the layout back, and with it BevTools, opened on the errors logged:"),
            new GuideCode(DevToolsFacts.ErrorBoundary),
            new GuideText("In the browser's console, `App.showDevTools()` calls into .NET through the app's JS bridge:"),
            new GuideCode(DevToolsFacts.ShowDevToolsTs),
            new GuideText("`Ctrl+Shift+D` is BevTools' own shortcut, which opens and closes it. Nothing of BevTools listens before it is attached, so `MainLayout` listens for the same keys until then, and steps aside once it's there:"),
            new GuideCode(DevToolsFacts.Shortcut),
            new GuideText("`AppDevTools.Open` ignores a second ask while the first still downloads BevTools, and shows a snack bar when the loader can't open it, saying why:"),
            new GuideCode(DevToolsFacts.Open)
        ],
        new("button", "You add a Report a problem button that should open BevTools on the errors. What does its handler do?",
        [
            new("publish", "PubSubService.Publish(ClientAppMessages.SHOW_DEV_TOOLS, \"logs level:error\")", true, "The same message as the error page: AppDevTools loads, attaches and opens it, and explains a refusal.", IsCode: true),
            new("loader", "await bevToolsLoader.OpenAsync(\"logs\", \"level:error\")", false, "It opens, but skips AppDevTools' guard against a second download and its snack bar when it can't open.", IsCode: true),
            new("keys", "Simulate Ctrl+Shift+D through JavaScript", false, "Once BevTools is attached, that shortcut closes it as often as it opens it.")
        ]));

    public static readonly GuideStop Where = new("where", "Where it runs", BitIconName.Devices3, "Loaded at startup, or only when asked for",
        "Development and the native apps start with BevTools; a browser elsewhere downloads it the first time it's opened.",
        [
            new GuideVisual(DevToolsVisuals.Runs),
            new GuideText("Where BevTools is registered at startup, it sees everything from the first render. In the browser outside Development, `Bit.BevTools.Loader` is all the app starts with: `Bit.BevTools.wasm` is a lazily loaded assembly, which nobody downloads until they open BevTools, and the loader then attaches it to the running app."),
            new GuideCode(DevToolsFacts.Registration),
            new GuideCode(DevToolsFacts.LazyLoad),
            new GuideList(
                "A BevTools attached that late sees only what happens after it is attached, apart from the logs, and outside Production the Support panel: `AutoStart = BevToolsAutoStart.Logs` keeps what the app logged from its start, and the Logs panel shows that too.",
                "AOT builds don't lazy load it: the assembly ships with the app, and BevTools is still attached only on demand.",
                "Offline, a browser that never opened BevTools can't download it, and the snack bar says so.",
                "Every BevTools also gets the Support panel of Belemetry, the app's telemetry library (`AddBelemetry` in `AppBevTools`): the session's diagnostic timeline and exception groups, and a support bundle to capture. Outside Production, Belemetry records that timeline from the app's start wherever BevTools can be opened, so one opened later in the browser shows what came before it too; a Production browser keeps no timeline."),
            new GuideCallout(true, "On Blazor Server outside Development, only with DevTools_Use", "One server process serves every visitor there, so BevTools' panels show whoever opens them the server side objects of their circuit. It opens only for a user who holds the `DevTools_Use` feature, as global admins do, and `Authorize` asks again on every open; anyone else gets a snack bar. The `/diagnostic` page shows everyone the report the App tab shows.")
        ],
        new("before", "A user hit an error on the Production web app, then opened BevTools. Which panel shows what happened before?",
        [
            new("logs", "Logs", true, "AutoStart keeps the logs from the app's start, before BevTools was downloaded."),
            new("errors", "Errors", false, "It sees only what happens after BevTools is attached; the error's log entry is in Logs."),
            new("network", "Network", false, "Calls made before the attach weren't recorded; the loader only keeps the logs.")
        ]));

    public static readonly GuideStop Panels = new("panels", "Panels", BitIconName.WebComponents, "What BevTools shows",
        "Your components, what happened in order, and the device itself, each in a panel of its own.",
        [
            new GuideVisual(DevToolsVisuals.Panels),
            new GuideText("`Ctrl+K` searches and opens the command palette."),
            new GuideCallout(false, "Secrets never reach a panel", "Everything BevTools reads is redacted where it is captured: passwords, tokens, keys, cookies and connection strings never reach a panel, an export or a trace."),
            new GuideText($"The [BevTools guide]({DevToolsFacts.BevToolsGuideUrl}) has the rest, its companion window and its browser extension included.")
        ],
        new("renders", "A list page feels slow on a phone, and you suspect a component renders too often. Where do you look?",
        [
            new("profiler", "Profiler and Diagnostics", true, "Render counts and durations, why each render happened, and a finding when one renders far more than it needs to."),
            new("network", "Network", false, "That shows the HTTP calls; a render costs no request."),
            new("logs", "Logs", false, "Renders aren't logged; the Profiler counts them.")
        ]));

    public static readonly GuideStop Logs = new("logs", "Logs", BitIconName.TextDocument, "The Logs panel",
        "What the app logged, filtered down to the entries that matter.",
        [
            new GuideTable(["Type", "Finds"],
            [
                ["any text", "entries that contain it"],
                ["`/regex/`", "entries that match it"],
                ["`level:warning`", "warnings and worse"],
                ["`category:`", "one logger's entries"],
                ["`trace:`", "one trace's entries"]
            ]),
            new GuideText("Each entry opens with its details and a Copy button."),
            new GuideText("The `BevTools` section of `Logging` in `appsettings.json` decides what the panel gets: `Information` and above by default, with the noisiest libraries held to `Warning`."),
            new GuideCode(DevToolsFacts.LogsSettings),
            new GuideText("Apart from the panel, the `DiagnosticLogger` provider keeps the recent entries in memory too, the newest 1,000, cleared when the signed-in user changes."),
            new GuideCode(DevToolsFacts.DiagnosticLogger),
            //#if (signalR == true)
            new GuideText("The chatbot's `CheckLastError` tool reads it: it asks the user's device, over SignalR, for its last error or critical entry."),
            //#endif
            new GuideText("The Logging, OpenTelemetry and health checks board (`/boards/logging-telemetry-health`) has the rest of the `Logging` section.")
        ],
        new("trace", "You need every log entry of one failing request, and nothing else. What do you type in Logs?",
        [
            new("trace", "trace: and the request's trace id", true, "Every entry of that request carries its trace, whatever its level or category."),
            new("level", "level:error", false, "That shows every request's errors, and none of this one's warnings or information."),
            new("url", "A /regex/ of the request's url", false, "Only entries whose message names the url match.")
        ]));

    public static readonly GuideStop Report = new("report", "The report", BitIconName.DiagnosticDataViewerApp, "The App tab's diagnostic report",
        "The device's facts, then what the server makes of the call, ready to copy into a support ticket.",
        [
            new GuideText("The App tab is the app's own, `AppDevToolsPanel`, added by `AppBevTools.Configure`. It shows the same report as the `/diagnostic` page, `DiagnosticReport`. It opens on the telemetry context, read on the device; Show more asks `DiagnosticController.PerformDiagnostic`, which builds the server's part with `ServerDiagnosticService`, and the device's runtime facts follow."),
            new GuideText(DevToolsFacts.ShowMoreWhy),
            new GuideVisual(DevToolsVisuals.Report),
            new GuideList(
                "`Client IP` is the proxy's address rather than the visitor's, unless `ForwardedHeaders:KnownIPNetworks` trusts that hop.",
                "`Endpoint` leaves out the query string: it carries one-time codes on the confirm and reset links.",
                "`Server UTC` is there to be read against the device's `ClientDateTime`: an instantly expired token or a one-time code that never matches is usually the two clocks disagreeing.",
                "Copy puts all of it on the clipboard, for a support ticket."),
            new GuideText("Headers come as they arrived, except those that carry a credential:"),
            new GuideVisual(DevToolsVisuals.Redactions),
            new GuideCode(DevToolsFacts.Redact),
            new GuideCallout(false, "Credentials stay out of the output", "A wrong or missing credential is still diagnosable from the scheme, the token's two ends and the cookies' names, while no token or session value reaches an issue tracker or an AI agent's transcript.")
        ],
        new("paste", "A user pastes their report into a public issue. What of their session does it show?",
        [
            new("ends", "The token's scheme and its first and last 10 characters, and their cookies' names", true, "Enough to tell one token from another; the rest of it, and every cookie's value, is redacted."),
            new("nothing", "Nothing at all about how they signed in", false, "Authorization keeps its scheme and both ends, and Cookie its names, so a credential problem can still be seen."),
            new("all", "The whole Authorization header, as every header is shown as it arrived", false, "Authorization, Cookie and the other credential headers are redacted.")
        ]));

    public static readonly GuideStop Paths = new("paths", "Three paths", BitIconName.Org, "The same report over each path",
        "One service answers every path, so their answers can be compared.",
        [
            new GuideText("`ServerDiagnosticService` is the single body behind every door to the report. Behind a proxy each door is its own path to the origin, and a forwarding rule can be right for one and wrong for another: ask over each and compare."),
            new GuideTable(["Path", "Caller", "Access"], DevToolsFacts.Paths),
            new GuideCode(DevToolsFacts.Service),
            //#if (signalR == true)
            new GuideText("The answers read almost the same, so the page shows one at a time: Ask over SignalR asks again over the socket and replaces what is on screen, and the `Via:` line at the top says which path answered. The hub fills in the handshake's request first, since SignalR carries none:"),
            new GuideCode(DevToolsFacts.Hub),
            //#endif
            //#if (signalR == true || notification == true)
            new GuideText("Only the http path sends the tests, above the report: a test push notification when the device is subscribed, and a test SignalR message when it's connected, saying whether it arrived with its custom action, as a simple message, or not at all."),
            //#endif
        ],
        new("ip", "Behind your proxy, one path's report shows the proxy's address as the Client IP. What's wrong?",
        [
            new("forwarding", "ForwardedHeaders:KnownIPNetworks doesn't trust the hop that path takes", true, "The server then keeps the proxy's address; each path can reach the origin its own way."),
            new("hidden", "Nothing: the report hides visitors' addresses", false, "It shows the address the server resolved; only credentials are redacted."),
            new("cache", "The report was cached by the proxy", false, "PerformDiagnostic answers with Cache-Control: no-store.")
        ]));

    public static readonly GuideStop AppTab = new("app-tab", "App tab buttons", BitIconName.Settings, "What a support session asks the app to do",
        "Throw a test error, clear the app's files, update it, and open Hangfire's dashboard.",
        [
            new GuideTable(["Button", "Does"],
            [
                ["Throw test error", $"Throws an exception nothing handles, to prove {DevToolsFacts.Trackers}."],
                ["Clear app files", "Signs out and clears what the app keeps on this device, then reloads."],
                ["Update app", "Checks for an update and installs it now, through `IAppUpdateService.ForceUpdate()` (the Force update board, `/boards/force-update`)."],
                ["Hangfire dashboard", "Opens `/hangfire` in a new tab, signed in, for a user who holds `AppFeatures.System.Jobs_Manage`."]
            ]),
            new GuideText("Throw test error alternates between an unknown exception, `InvalidOperationException`, and a known one, `DomainLogicException`, both with test data. Its button is deliberately not wrapped in `WrapHandled`, which would catch the very exception it exists to throw."),
            new GuideCode(DevToolsFacts.ThrowTestError),
            new GuideText("Clear app files signs out, then clears the app's storage, local and session storage, cache storages and cookies:"),
            new GuideCode(DevToolsFacts.ClearAppFiles),
            new GuideList(
            [
                //#if (signalR == true)
                "It also deletes the AI chat's conversation kept on the device.",
                //#endif
                //#if (offlineDb == true)
                "With the offline database, it first pushes the changes it still holds, for up to 5 seconds, then deletes it.",
                //#endif
                "On the web it uninstalls the service worker and reloads, with `BitBswup.forceRefresh()`; a hybrid app reloads itself.",
                //#if (signalR == true)
                "The chatbot's `ClearAppFiles` tool asks a user's device for the same over SignalR (`CLEAR_APP_FILES`), once the user approves it on screen."
                //#endif
            ]),
            new GuideText("Hangfire's dashboard signs the user in by the `access_token` cookie, which has to land on the app's own origin. So the button shows only where the browser itself runs the app and the app's server serves it, Blazor WebAssembly or Auto: Blazor Server, a hybrid app and a statically hosted web app don't show it. It refreshes the token, has `IUserController.UpdateSession` write the cookie, then opens the dashboard:"),
            new GuideCode(DevToolsFacts.Hangfire),
            new GuideText("The Status tab beside it, `AppStatusPagePanel`, reads the app's status page the moment it opens: its components, open incidents, planned maintenance, and the notice the app shows its users for them (the Logging, OpenTelemetry and health checks board, `/boards/logging-telemetry-health`).")
        ],
        new("hangfire", "An admin with Jobs_Manage opens BevTools in the Windows app and finds no Hangfire button. Why?",
        [
            new("hybrid", "A hybrid app can't put the dashboard's cookie in the browser that would open it", true, "The cookie has to land in the browser that runs the app, on the app's own origin; open the web app instead."),
            new("2fa", "They haven't signed in with two-factor authentication", false, "The button asks for Jobs_Manage alone; the platform is what hides it."),
            new("production", "The dashboard is turned off in Production", false, "The server maps /hangfire in every environment, behind Jobs_Manage.")
        ]));

    public static readonly GuideStop YourTab = new("your-tab", "Your own tab", BitIconName.Add, "Adding a tab of your own",
        "One line in AppBevTools.Configure, and a plain component of the app.",
        [
            new GuideText("Add it in `AppBevTools.Configure`, which serves both ways BevTools runs: registered at startup, and attached on demand."),
            new GuideCode(DevToolsFacts.Configure),
            new GuideCode(DevToolsFacts.NewPanel),
            new GuideList(
                "1. Write `MyFeaturePanel` as an ordinary component of the app. It gets no parameters, and injects the app's services as any component does.",
                "2. Add it with `AddPanel`, its id and its title: it shows as a tab of BevTools.",
                "3. Open it with `App.showDevTools('my-feature')`, or publish `SHOW_DEV_TOOLS` with `my-feature`."),
            new GuideCallout(true, "Keep it a plain component of the app", "The router lists the public types of `Boilerplate.Client.Core` before a lazily loaded `Bit.BevTools.wasm` is there, so a public type that derives from a Bit.BevTools type, like `BevToolsTab` or `IBevToolsExtension`, stops the app from starting outside Development. Keep the tab a plain component, as `AppDevToolsPanel` is; a type that has to derive from one is an `internal` C# class.")
        ],
        new("start", "You write public class MyPanel : BevToolsTab. It works in Development, but the Production web app won't start. Why?",
        [
            new("router", "The router lists that public type before Bit.BevTools.wasm is downloaded", true, "Make it a plain component, or an internal class."),
            new("register", "It needs registering in Program.cs too", false, "AppBevTools.Configure serves both ways BevTools runs; nothing else registers a tab."),
            new("parameters", "A tab must take its services as parameters", false, "A tab gets no parameters; it injects what it needs.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops = [Why, Opening, Where, Panels, Logs, Report, Paths, AppTab, YourTab];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.Bug, "BevTools runs inside the app, in every environment and on every platform: the first stop of a support session."),
        new(BitIconName.TouchPointer, "7 taps on the header's empty space, Ctrl+Shift+D, App.showDevTools() and the error page's button all publish SHOW_DEV_TOOLS."),
        new(BitIconName.Devices3, "Development and the native apps load it at startup; a browser elsewhere downloads it on first open, and keeps the logs from the start."),
        new(BitIconName.Blocked, "Not on Blazor Server outside Development; the /diagnostic page still works there."),
        new(BitIconName.TextDocument, "Logs filter by text, /regex/, level:, category: and trace:; the BevTools logging section decides what they get."),
        new(BitIconName.DiagnosticDataViewerApp, "The App tab's report: the device's context, then the call as the server sees it, credentials redacted, ready to copy."),
        new(BitIconName.Org, "One service answers every path to the report: compare them when a proxy is in between."),
        new(BitIconName.Settings, "Throw test error, Clear app files, Update app and Hangfire's dashboard, each for a support session."),
        new(BitIconName.Add, "A tab of your own: AddPanel in AppBevTools.Configure, a plain component, never a public Bit.BevTools type.")
    ];
}
