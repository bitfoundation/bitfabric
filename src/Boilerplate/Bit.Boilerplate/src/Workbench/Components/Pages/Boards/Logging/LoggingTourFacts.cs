//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Logging;

/// <summary>
/// How the project logs, traces, measures and checks its own health, stop by stop, read from the code each stop points at,
/// in the template's conditions of what each part describes.
/// </summary>
public static class LoggingTourFacts
{
    public static readonly GuideStop Logs = new("logs", "ILogger", BitIconName.EditNote, "ILogger: what happened, with its context",
        "One ILogger call reaches every place the project's logs go.",
        [
            new GuideText("Every project logs through `ILogger<T>` from `Microsoft.Extensions.Logging`: the console, the Aspire dashboard, the exporters and the in-app Logs panel all read the same entries. A component takes it with `[AutoInject]`, a service in its constructor."),
            new GuideCode(LoggingFacts.Logger),
            new GuideList(
                "`LogError` with the exception for a failure, `LogWarning` for something unusual, `LogInformation` for the flow of things.",
                "Pass values through the message's `{Placeholders}` rather than an interpolated string: each one becomes a field you can filter on, and the message stays one template."),
            new GuideText("To give every entry inside a block the same context, like the user or the order it's about, open a scope with `BeginScope`. Its values travel with each entry written inside it, and the exporters turn them into attributes. The project's client does it when the signed-in user changes:"),
            new GuideCode(LoggingFacts.Scope)
        ],
        new("scope", "Every log written while an order is processed should carry its OrderId, without repeating it in each message. What do you use?",
        [
            new("scope", "logger.BeginScope with a dictionary holding OrderId, around the work", true, "Every entry written inside it carries OrderId as a field."),
            new("interpolate", "$\"... {orderId}\" in every message", false, "That bakes it into the text: nothing to filter on, and you repeat it everywhere."),
            new("static", "A static field the messages read it from", false, "It's shared by every request at once, so entries would carry another order's id.")
        ]));

    public static readonly GuideStop Activities = new("activities", "Traces and metrics", BitIconName.Stopwatch, "Activities and meters: how long, and how many",
        "An activity times an operation; a meter counts what is going on.",
        [
            new GuideText("A log says what happened. An activity says how long an operation took and what it was part of, across the client and the servers. The project has one `ActivitySource` and one `Meter` of its own, `ActivitySource.Current` and `Meter.Current`, both named `Boilerplate`, and every project exports them:"),
            new GuideCode(LoggingFacts.SourceAndMeter),
            new GuideCode(LoggingFacts.Activity),
            new GuideList(
                "It measures how long the operation takes, with no stopwatch of yours.",
                "It joins the request's trace, so you see it inside the request that ran it, across services.",
                "Slow operations and bottlenecks show in the Aspire dashboard, Application Insights or any other backend."),
            new GuideText("For a count, like operations in progress, create an instrument on `Meter.Current`. " + LoggingFacts.CounterText),
            new GuideCode(LoggingFacts.Counter),
            new GuideCallout(false, "Name it the OpenTelemetry way", "A lowercase `area.thing` name, `active_` for a count of things in progress, and the unit in curly braces, like `{conversation}` or `{call}`."),
            //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
            new GuideText("AI token usage needs no code of yours: every `IChatClient`, embedding generator and speech client registered with `.UseOpenTelemetry()` records `gen_ai.client.token.usage` (meter `Experimental.Microsoft.Extensions.AI`), with `gen_ai.token.type` set to `input` or `output`."),
            //#endif
            //#if (signalR == true)
            new GuideText("`ChatbotMetrics` adds to the same instrument what those clients can't see: voice calls (`gen_ai.operation.name` = `realtime`), and the split into `input_text`, `input_audio`, `input_image`, `input_cached`, `output_text`, `output_audio` and `output_reasoning` tokens that the provider's bill depends on."),
            new GuideCallout(true, "Token types overlap", "`input_cached` is part of `input_text`, so filter by one `gen_ai.token.type` before you sum."),
            //#endif
        ],
        new("counter", "A dashboard should show how many file imports are running right now. What do you add?",
        [
            new("updown", "An UpDownCounter on Meter.Current: Add(1) as one starts, Add(-1) in a finally", true, "It's a live count, exported as a metric, and the finally keeps it right when an import fails."),
            new("log", "A log line at the start and the end of each import", false, "Outside Development most such lines are sampled away, and a count of lines isn't a live number."),
            new("activity", "An activity around each import", false, "That times each import; it doesn't tell how many are running at once.")
        ]));

    public static readonly GuideStop Levels = new("levels", "Log levels", BitIconName.Filter, "Which entries reach which place",
        "One file sets the level each logger provider gets, for every project.",
        [
            new GuideText($"`{LoggingFacts.SharedSettingsFile}` holds the `Logging` section every project reads. `LogLevel` is the default; a provider's own section, like `Belemetry` or `BevTools`, replaces it for that provider alone."),
            new GuideCode(LoggingFacts.LogLevels),
            new GuideTable(["Section", "Default", "Where its entries go"],
            [
                ["`LogLevel`", "Warning", "Every provider without a section of its own"],
                ["`Belemetry`", "Warning", $"The exporters: {string.Join(", ", LoggingFacts.ExporterNames)}"],
                ["`Console`", "Warning", "Server.Web, Server.Api, Client.Maui's and Client.Linux's console: the device log, logcat on Android, the terminal on Linux"],
                ["`...WebAssemblyConsoleLoggerProvider`", "Warning", "Client.Web's browser console. The key is the provider's full type name: a short one matches nothing and the section is ignored"],
                ["`EventLog`", "Warning", "Windows' event log: the servers, Client.Maui on Windows and Client.Windows"],
                ["`EventSource`", "Warning", "Event source, for the servers, Client.Maui, Client.Windows and Client.Linux"],
                ["`BevTools`", "Information", "The Logs panel of the in-app dev tools"],
                ["`DiagnosticLogger`", "Information", "The recent entries a client keeps in memory"],
                ["`Debug`", "None", "The debugger's output, off"]
            ]),
            new GuideList(
                "`Microsoft.EntityFrameworkCore.Database.Command` at Information puts every SQL query in the logs, which helps while you debug.",
                "`Microsoft.Hosting.Lifetime` at Information keeps the lines that say the app started and where it listens.",
                "`ExceptionHandlerMiddleware` is `None`, as the project's own exception handler logs each exception, and `DefaultHealthCheckService` is `Error`.",
                "`BevTools` and `DiagnosticLogger` keep Polly, ASP.NET Core, Redis, FusionCache and HttpClient's handler at Warning, so the app's own entries stand out."),
            new GuideCallout(true, "Set the level where the entries go", "Each section decides for its own provider. Raising `LogLevel:Default` changes nothing in the dashboard, which reads `Belemetry`.")
        ],
        new("levels", "You set Logging:LogLevel:Default to Information, yet the Aspire dashboard still shows only warnings. Why?",
        [
            new("section", "The Belemetry section sets its own level, Warning, for the exporters", true, "A provider's section replaces LogLevel for it; set Belemetry's too."),
            new("restart", "The dashboard caches the old level", false, "The dashboard only shows what it gets; the app decides what it sends."),
            new("dev", "Information never leaves the machine", false, "It does, once Belemetry's level lets it; outside Development it's then sampled.")
        ]));

    public static readonly GuideStop InApp = new("in-app", "Logs in the app", BitIconName.Bug, "The logs, inside the app",
        "Any device, any environment: the Logs panel shows what the app logged.",
        [
            new GuideText("What the app logs can be read inside the app, on any device and in every environment, in the Logs panel of bit BevTools, the app's in-app dev tools (the In-app dev tools board, `/boards/in-app-dev-tools`). Tap the empty space of the app's top bar 7 times, or press `Ctrl+Shift+D`, then open Logs."),
            new GuideList(
                "Entries filter by text, `/regex/`, `level:warning`, `category:` and `trace:`, and each one opens with its exception, scopes and trace id.",
                "The `BevTools` section of `Logging` decides what the panel gets: Information and above."),
            new GuideCode(LoggingFacts.BevTools),
            new GuideText("In the browser outside Development, BevTools itself is downloaded the first time it's opened. `BevToolsAutoStart.Logs` keeps what was logged from the app's start all the same, so the panel shows what happened before the support session began."),
            //#if (signalR == true)
            new GuideText("The `DiagnosticLogger` provider keeps the recent entries in memory as well: on the client runtimes (Blazor WebAssembly, MAUI, Windows, Linux) in every environment, and on a Blazor Server host in Development only. It's cleared when the signed-in user changes. The chatbot's `CheckLastError` tool reads the device's last error from it, over SignalR (`SharedAppMessages.UPLOAD_LAST_ERROR`).")
            //#else
            //#if (IsInsideProjectTemplate == true)
            /*
            //#endif
            new GuideText("The `DiagnosticLogger` provider keeps the recent entries in memory as well: on the client runtimes (Blazor WebAssembly, MAUI, Windows, Linux) in every environment, and on a Blazor Server host in Development only. It's cleared when the signed-in user changes.")
            //#if (IsInsideProjectTemplate == true)
            */
            //#endif
            //#endif
        ],
        new("in-app", "A tester hit an error on their phone, in Production, and only then opened BevTools. Does the Logs panel show it?",
        [
            new("yes", "Yes: what was logged since the app started is kept for it", true, "BevToolsAutoStart.Logs keeps the entries before the panel opens."),
            new("after", "No, it only records from the moment it opens", false, "That's what AutoStart.Logs prevents: a support session opens it after the problem."),
            new("dev", "No, BevTools only works in Development", false, "It works in every environment; outside Development the browser downloads it when it's first opened.")
        ]));

    public static readonly GuideStop Exporters = new("exporters", "Exporters", BitIconName.Send, "Where the telemetry goes",
        "bit Belemetry sends logs, traces and metrics to each exporter whose setting is there.",
        [
            new GuideText("Every project sends its telemetry through [bit Belemetry](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Belemetry). `ConfigureAppTelemetry` adds each exporter whose setting is there, so turning one on is a setting, not code:"),
            new GuideVisual(LoggingVisuals.Pipeline),
            new GuideTable(["Setting", "What it turns on"], LoggingFacts.ExporterSettings),
            new GuideCode(LoggingFacts.Exporters),
            //#if (appInsights == true)
            new GuideText("The CD workflow builds every app with the `APPLICATION_INSIGHTS_CONNECTION_STRING` secret as `ApplicationInsights:ConnectionString`, the server and the clients alike, since the clients read no setting at run time. Application Insights tells apps apart by their cloud role, the environment and the service name (`[Production]/serverapi`, `[Test]/Boilerplate.Client.Web`), so Test and Production can share a resource. OTLP backends get the environment as `deployment.environment.name`."),
            //#endif
            new GuideTable(["Who", "What it sends"],
            [
                ["Server.Api and Server.Web", "Requests, EF Core commands, Hangfire jobs, HttpClient calls and FusionCache, besides the app's own logs, activities and meters. Its metrics also carry what ASP.NET Core measures: request durations by route and status, live SignalR connections, Identity's sign-ins, sign-ups and token checks, authentication and authorization results, and the MCP servers' calls (`ConfigureTelemetry` in `WebApplicationBuilderExtensions.cs`)."],
                ["Client.Web, Client.Windows, Client.Maui and Client.Linux", "The page's own telemetry, page views, clicks, web vitals, JavaScript errors and fetch calls, besides the app's .NET logs, traces and metrics. Page views, clicks, sessions and the ids that recognize a device wait for the Analytics consent (`ConsentService`)."]
            ]),
            //#if (sentry == true)
            new GuideCallout(false, "Sentry in the native apps", "Client.Maui and Client.Linux also run `Sentry.Maui`, for crashes only: Belemetry's Sentry exporter sends every other error, as in the other projects."),
            //#endif
        ],
        new("datadog", "Your company watches everything in Datadog. What do you change to send it the app's telemetry?",
        [
            new("otlp", "Set OTEL_EXPORTER_OTLP_ENDPOINT, with the API key in OTEL_EXPORTER_OTLP_HEADERS", true, "Datadog takes OTLP, and ConfigureAppTelemetry adds the exporter once the setting is there."),
            new("sdk", "Add Datadog's .NET SDK to every project", false, "The projects already export OpenTelemetry; a second pipeline would send everything twice."),
            new("exporter", "Write an exporter of your own in ConfigureAppTelemetry", false, "OTLP is already one: only its address and key are missing.")
        ]));

    public static readonly GuideStop Sampling = new("sampling", "Sampling", BitIconName.CalculatorPercentage, "Sampling: every surprise, a few of the rest",
        "Outside Development, unexpected errors and slow spans are all kept, the rest at 5%.",
        [
            new GuideText("Sending everything a busy app logs and traces costs money and storage, and most of it says the same thing. So outside Development, every unexpected error and every span slower than a second is kept (a background job only when it fails, as minutes are its normal pace), while known and transient exceptions, warnings, information and the other spans are kept at 5%. In Development everything but the health checks is exported, for debugging."),
            new GuideVisual(LoggingVisuals.Sampling),
            new GuideCode(LoggingFacts.Sampling),
            new GuideList(
                "It's decided on the trace id, so a kept request keeps its client and server spans and its logs together.",
                "Each kept item carries its ratio, so OTLP backends and Application Insights count it for the ones dropped.",
                "Sampling comes after the levels: an entry `Belemetry`'s level lets through is then kept at 5%, unless it's an unexpected error.",
                "Metrics aren't sampled, but outside Development the ones nothing reads aren't exported: a component's renders and parameter updates, an event handler's duration, the router's match attempts, the HTTP client's connection pool, and the counters that help only while watching a problem live, such as the JIT's, Kestrel's, SignalR's, the cache's and sign-in's. Application Insights gets the rest every five minutes. Health check calls aren't exported either, nor the WebSockets of Blazor Server and SignalR, which last as long as a tab, though what fails within them is.",
                "The servers sample their logs with `AppLoggingSampler` before any logger provider sees them, the console included; outside a trace, it keeps every 20th entry of each category.",
                "The clients sample theirs in `AppBelemetryProcessor`, where they run on the device. Their in-app log viewers keep every entry.",
                "A known or transient exception is marked so it's sampled: `ClientExceptionHandlerBase` marks the entry it logs, `ApiServerExceptionHandler` the request's span."),
            new GuideCallout(false, "The page samples its own", "In the browser, the page's own telemetry (page views, clicks, fetch calls) is kept at 5% too, by `Browser.RecordSampleRatio` in `ConfigureAppTelemetry`: a fetch call on its trace id, so a kept request keeps its page's span with its server's, and page views and clicks, which have no trace, on the session id, so one session in twenty keeps them all, while JavaScript errors, failed or slow calls and poor web vitals are always kept. The page load's navigation timings aren't recorded: the web vitals measure what a visitor waits for. In the Windows, Android and iOS apps it all passes through the processor like the rest.")
        ],
        new("sampling", "In Production, a user saw \"Product not found\", a known exception. You can't find it in the dashboard. Why?",
        [
            new("sampled", "Known exceptions are kept at 5%, and this one wasn't", true, "Only unexpected errors are always kept; the logs around a known one are a sample."),
            new("broken", "The exporter is down", false, "Then the unexpected errors would be missing too; check for them first."),
            new("warning", "Known exceptions are never logged", false, "They are logged, and marked, so they are sampled rather than kept.")
        ]));

    //#if (aspire == true)
    public static readonly GuideStop Dashboard = new("dashboard", "Aspire dashboard", BitIconName.ViewDashboard, "The Aspire dashboard",
        "Every service's logs, traces and metrics in one place, locally and in a deployment.",
        [
            new GuideText("Run the project through `Boilerplate.Server.AppHost` and the .NET Aspire dashboard opens at `https://localhost:2030`, with every service's logs, its distributed traces, its metrics (CPU, memory, request rates and your own) and the resources that run, with their health."),
            new GuideList(
                "Logs and traces show up as they happen.",
                "Logs filter by level, category, service and time.",
                "A trace shows how a request flowed through the system, and which part was slow."),
            new GuideText("A Docker Compose deployment runs the dashboard next to the apps, on the server's loopback; the deploy skill (`.github/agents/deploy.agent.md`) says how to open it. It keeps its telemetry in SQLite on a volume, so a restart or a deployment doesn't lose it, and holds 100,000 logs and 100,000 traces at most, dropping the oldest. Outside Development it gets the sample the last stop described: every unexpected error and slow span, though not always the rest of its trace."),
            new GuideTable(["Who", "How its telemetry reaches the dashboard"],
            [
                ["The servers", "Over gRPC, inside the Compose network."],
                ["The pages, the Windows, Linux, Android and iOS apps, the landing page", "They can't reach that endpoint, so they post over OTLP/HTTP to `Belemetry:OtlpEndpoint`. The CD workflow (`.github/workflows/cd-template.yml`) builds the apps with the web app's own address there, which Server.Web's pages, Blazor Server's included, get as Belemetry's `BrowserEndpoint`; the deploy job gives the landing page its own."],
                //#if (cloudflare == true)
                ["The Cloudflare tunnel", "Sends `/v1/traces`, `/v1/logs` and `/v1/metrics` on both hostnames, the web app's and the landing page's, to the dashboard's OTLP/HTTP port."]
                //#else
                //#if (IsInsideProjectTemplate == true)
                /*
                //#endif
                ["Caddy, the reverse proxy", "Sends `/v1/traces`, `/v1/logs` and `/v1/metrics` on both hostnames, the web app's and the landing page's, to the dashboard's OTLP/HTTP port."]
                //#if (IsInsideProjectTemplate == true)
                */
                //#endif
                //#endif
            ]),
            new GuideList(
                "The apps send their errors, logs, traces and metrics without asking: only page views, clicks, sessions and the ids that recognize a device wait for the user's Analytics consent (`ConsentService`).",
                "Anyone can post telemetry to that address, as with an Application Insights connection string or a Sentry DSN in a page; the dashboard's pages and its API keep their token and key.",
                "The dev MCP server (`/dev-mcp`), which lets an AI agent read a deployment, reads it with `ListLogs`, `ListTraces` and `GetTrace` through the dashboard's telemetry API, at `AspireDashboard:Url` with the key in `AspireDashboard:ApiKey`. The app host's publish sets both, and the deploy job makes the key, and the token the dashboard's sign-in page asks for, on the first deployment.")
        ],
        new("dashboard", "In a deployment, the servers' telemetry reaches the dashboard, but the Android app's errors never do. Where do you look?",
        [
            new("endpoint", "The app's build: Belemetry:OtlpEndpoint, the address it posts to", true, "The apps post over OTLP/HTTP to the address they were built with."),
            new("consent", "The user's consent", false, "Errors are sent without it; only analytics, like page views and clicks, waits for it."),
            new("grpc", "The dashboard's gRPC port", false, "That's the servers' way in, inside Compose; the apps can't reach it.")
        ]));
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideStop Dashboard = new("dashboard", "Seeing it", BitIconName.ViewDashboard, "Where you read it",
        "No dashboard comes with the project: point OTLP at the backend you use.",
        [
            new GuideText("This project was made without .NET Aspire, so no dashboard runs next to it. Set `OTEL_EXPORTER_OTLP_ENDPOINT` to the OTLP backend you read your telemetry in, and every project sends it there."),
            new GuideList(
                "While you develop, the Logs panel of BevTools and the console show what the app logs.",
                "The dev MCP server (`/dev-mcp`), which lets an AI agent read a deployment, reads an Aspire dashboard's telemetry API with `ListLogs`, `ListTraces` and `GetTrace` when `AspireDashboard:Url` and `AspireDashboard:ApiKey` point at one.")
        ],
        new("dashboard", "You run the servers on your machine and want to see a request's trace. What do you set?",
        [
            new("otlp", "OTEL_EXPORTER_OTLP_ENDPOINT, to a local OTLP backend", true, "Every project exports to it once it's set."),
            new("log", "Logging:LogLevel:Default to Trace", false, "That's log levels; traces go out through an exporter."),
            new("console", "Nothing: traces are written to the console", false, "The console only gets logs.")
        ]));
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideStop Endpoints = new("endpoints", "Health endpoints", BitIconName.Health, "Three addresses that say how the app is",
        "/health for readiness, /alive for liveness, /bitfabric/v1/health for the detail.",
        [
            new GuideText("A health check answers one question about one dependency: Healthy, Degraded or Unhealthy. The addresses gather them, and a load balancer or a monitor reads the answer from the status code alone:"),
            new GuideVisual(LoggingVisuals.Statuses),
            new GuideTable(["Address", "Runs", "Answers"],
            [
                ["`/health`", "Every registered check: readiness", "One word, anonymous. 503 only when a check reports Unhealthy"],
                ["`/alive`", "Only the checks tagged `live`: liveness, which today is the disk space check alone", "One word, anonymous. 503 when that check is Unhealthy"],
                ["`/bitfabric/v1/health`", "Every check, in detail", "The report, for a user with `AppFeatures.System.Operations_View`, which only global admins have. 503 on Unhealthy too, with the report in the body either way"]
            ]),
            new GuideCode(LoggingFacts.Endpoints),
            new GuideList(
                "`/health` and `/alive` are mapped in every environment, and their answers are output-cached for 10 seconds, though never a failing (non-200) one.",
                "The detailed report keeps the HealthChecks UI format and adds each check's failure status, timeout, category, whether it only misses its settings (`isNotConfigured`) and its full exception, plus the time of the report. It's never cached.",
                "It also says which build answered and since when: `applicationVersion` (the informational version, which ends with the commit in a Release build), `instanceName` (the machine name) and `startedAt` (when the process started, in UTC), so a monitor marks deployments and restarts, instance by instance.",
                "And `projectId`, the id in the project's `bit.json`, which the build reads, so a monitor knows which project the app is. It's only served here, never on an anonymous address."),
            new GuideCallout(true, "Decide who may call /health", "Out of the box, anyone who reaches the server can call it, and an anonymous caller can drive the work behind it. Outside Development, decide deliberately whether to expose it publicly or to keep it to your load balancer's network ([aka.ms/dotnet/aspire/healthchecks](https://aka.ms/dotnet/aspire/healthchecks))."),
            new GuideText("The app has no page of its own that shows the report. Open `/bitfabric/v1/health` on the server signed in with `Operations_View`, or ask the environment's dev MCP server for `GetHealth`; the app's logs say what happened around a failure."),
            //#if (api == "Standalone")
            new GuideText("With a standalone API, `Server.Web` is a process of its own, so it serves its own `/bitfabric/v1/health`, with its disk space check (`binStorage`) and one of the API (`serverApi`), `/bitfabric/v1/settings` and `/deployment-configuration`, behind the same feature.")
            //#endif
        ],
        new("endpoints", "Your load balancer probes /health. Twilio, your SMS provider, is down. Does the instance leave the load balancer?",
        [
            new("no", "No: sms reports Degraded, and /health still answers 200", true, "An outside service is checked with a timeout and reports Degraded, so an outage doesn't drain a healthy instance."),
            new("yes", "Yes: /health answers 503 while any check fails", false, "Only an Unhealthy check makes it 503."),
            new("skip", "No: /health doesn't run the SMS check", false, "It runs every check; /alive is the one that runs only the live ones.")
        ]));

    public static readonly GuideStop BitFabric = new("bitfabric", "bit Fabric", BitIconName.PlugConnected, "What bit Fabric reads",
        "Everything a monitor reads lives under /bitfabric, behind a feature and an OAuth token.",
        [
            new GuideText("What [bit Fabric](https://bitfabric.co) reads lives under one prefix, `/bitfabric` (`BitFabricPaths`), each address with its version: the report at `/bitfabric/v1/health` and the settings at `/bitfabric/v1/settings`, and whatever it reads later goes under the same prefix. A change that would break one comes as `v2` next to it; only the anonymous `/health` and the OAuth documents, whose addresses their standards fix, have no version. The API reference lists them under the `bit Fabric` tag."),
            new GuideText("`/bitfabric` is an OAuth resource (`OAuthResources`, RFC 8707), so bit Fabric reads it with a token of its own instead of a user's session, minted through the same consent page as `/dev-mcp`. The report names every dependency and may carry a connection string in an exception, so granting a token takes more than reading it does:"),
            new GuideCode(LoggingFacts.BitFabricResource),
            new GuideList(
                "To grant one: the `Operations_View` feature and a session that signed in with two factor (`GrantPolicies` on the resource's row), because that token reads the report unattended.",
                "A token gets the report without the exceptions, nor the description a check that throws takes from its exception's message; only a signed-in user's own session reads them.",
                "The resource's metadata document, `/.well-known/oauth-protected-resource/bitfabric`, is anonymous like every RFC 9728 document: it lists the `bitfabric` scope, `bit_template_version` (the version `bit.json` records), so bit Fabric can tell an app made from bit-bp before it asks for a token, and `bit_environment`, such as Production or Test, which bit Fabric adds the app under.",
                "A refused token request says why in `error_description`, such as a revoked approval or a new password, so bit Fabric can tell its user."),
            new GuideText("`/bitfabric/v1/settings` says what is on and off in the deployment (`BitFabricSettingsDto`), never a secret, and a credential only as whether it is set. `DeploymentConfigurationReader` builds it, and `GetDeploymentConfiguration` reports its values from the same code:"),
            new GuideTable(["Part", "What it says"],
            [
                ["The project", "The template version and the options it was created with, as `bit.json` records them and the build reads them (`BitJson` in Server.Shared's csproj)"],
                ["The build", "The app's version, its commit, when the instance started and the .NET it runs on"],
                ["Rendering and caching", "The Blazor mode, pre-rendering, output and CDN edge caching, whether Cloudflare's cache can be purged, and where the service worker's asset list is"],
                ["Security", "The Strict-Transport-Security and Content-Security-Policy headers, the rate limit policies, whether two factor is required, passkeys and whether sign-up is open"],
                ["Languages and apps", "The languages and the default one, the app's store ids (`AppStores` in `appsettings.json`) and the minimum app versions a forced update requires"],
                ["Telemetry", "Its sampling, and how much the Aspire dashboard keeps"]
            ]),
            new GuideList(
                "Each server process answers for itself: a standalone api's answer leaves the rendering values null, and Server.Web answers the same address with its own settings, behind the feature alone.",
                "Every front end also serves `/.well-known/bit-app/v1.json`, anonymously: `server`, where `/bitfabric` and the metadata live; `front_end`, `server` when Server.Web renders the pages and `static` for the copy in `Boilerplate.Client.Web/wwwroot/.well-known` a statically hosted front end serves; and `manifest`, the web app manifest. Given the app's address, bit Fabric finds the rest from there.",
                "When you change a static front end's `ServerAddress`, change `server` in that file too, as you do the preconnect link in `index.html`."),
            new GuideText("To watch a deployed app, register it at [bitfabric.co](https://bitfabric.co). The consent page shows the `bitfabric` scope as \"bit Fabric\", access that turns on bit Fabric's features for the project, with what it covers today listed under it: the report without the failures' error texts, and the settings. Named for bit Fabric rather than one of its jobs, it stays one approval for whatever bit Fabric reads later."),
            new GuideCallout(false, "Not using bit Fabric?", "It's listed under `OAuth:Clients` in the server's `appsettings.json` with its one redirect uri, so the consent page shows it as vouched for rather than as an application that described itself. Remove it there.")
        ],
        new("bitfabric", "A check failed with a connection error. bit Fabric reads the report with its token. What does it see for that check?",
        [
            new("status", "Its status and what it talks to, without the exception", true, "A token never gets the exceptions, which can carry a server name or a connection string."),
            new("all", "Everything, the full exception included", false, "Only a signed-in user's own session reads the exceptions."),
            new("nothing", "Nothing: tokens can't read the report", false, "Reading the report is what the bitfabric scope is for.")
        ]));

    public static readonly GuideStop Checks = new("checks", "Platform checks", BitIconName.CheckList, "The checks of what every request needs",
        "What every request needs reports Unhealthy when it fails.",
        [
            new GuideText("`AddDefaultHealthChecks` adds the disk space check every server has, and `AddServerApiHealthChecks` the rest. The rule behind them: a dependency every request needs reports Unhealthy, which takes the instance out of the load balancer, because it couldn't serve anyway."),
            new GuideCode(LoggingFacts.PlatformChecks),
            new GuideTable(["Check", "What it proves", "When it fails"], LoggingFacts.PlatformRows),
            //#if (api == "Standalone")
            new GuideText("With a standalone API, `Server.Web` has its disk space check and also checks the API's `/alive` (`serverApi`, Degraded)."
                //#if (redis == true)
                + " With Redis, it has `redis-cache` too."
                //#endif
                ),
            //#endif
        ],
        new("certificate", "The app's certificate expires in three weeks. What do the health endpoints say?",
        [
            new("degraded", "appCertificate reports Degraded, and /health still answers 200", true, "It warns within 30 days of expiry, and turns Unhealthy only once the certificate has expired."),
            new("unhealthy", "/health answers 503 until it's renewed", false, "Not yet: an expired certificate is the Unhealthy case."),
            new("nothing", "Nothing: tokens keep being signed, so all is well", false, "That's why the check exists: signing and Data Protection never complain about an expired certificate.")
        ]));

    public static readonly GuideStop Outside = new("outside", "Outside services", BitIconName.Globe, "Every outside service, checked for real",
        "Each provider the app calls gets a check with a timeout, Degraded when it fails.",
        [
            new GuideText("Everything outside the app gets a check too, each with a timeout, and reports Degraded rather than Unhealthy: a provider's outage mustn't take an otherwise healthy instance out of the load balancer. Each one asks the provider something cheap that only passes with the app's real settings:"),
            new GuideTable(["Check", "What it does", "Category"], LoggingFacts.ExternalRows),
            new GuideList(
                "`website:<address>` is one check per site in `HealthChecks:Websites`, such as the landing page, a blog on WordPress or the docs, so a monitor watches them with the app. A GET, not a TCP connection, which succeeds behind a CDN such as Cloudflare whatever state the site is in; it gets 10 seconds, so a hanging site can't hold `/health` past a monitor's timeout.",
                "A site that failed says why in its description: its status code, a Cloudflare challenge, a name that doesn't resolve, a TLS or connection error, or no answer in time. A bare host is requested over https, and each request carries `v` with a new GUID in its query, so a CDN's edge cache can't answer for a site that is down; set `HealthChecks:BypassWebsitesCache` to false to request the addresses as they are.",
                "List the sites in `appsettings.json`, or as one value separated by commas or spaces, which one environment variable (`HealthChecks__Websites`) or one GitHub variable of the deployment carries. With none listed there's no entry.",
                "`emailDelivery` reports Degraded without an SPF record, with one that ends in `+all`, or without exactly one DMARC record with a policy at `_dmarc.<domain>` or its organizational domain: Gmail, Outlook and Yahoo then put the app's mail, sign-in codes and magic links included, in spam or drop it.",
                "It looks DKIM up only at the selectors Google Workspace, Microsoft 365, Azure Communication Services, SendGrid, Mailjet, Mandrill and Resend use for every customer, and reports it in the entry's data without changing the status. With Sign in with Apple configured, the data also notes that mail to Apple's private relay (`privaterelay.appleid.com`) arrives only once the domain is registered with Apple, which no API can confirm.",
                "`emailDelivery` is left out where mail is caught rather than delivered: the shared ethereal.email mailbox, or a loopback SMTP server such as Mailpit in development."),
            //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
            new GuideCallout(false, "The AI checks ask for real", "Each sends a real, minimal request through the same client the feature uses, so a key, model, voice or quota problem shows in the check the way it would in the feature. Providers reject an invalid key (401) before they look at the rest."),
            //#endif
        ],
        new("website", "Your landing page sits behind Cloudflare and its server is down, while the edge still has its page cached. What does its website check say?",
        [
            new("fails", "It fails: the GET carries a new v in its query, so the edge can't answer for the site", true, "Unless HealthChecks:BypassWebsitesCache is false, each request skips the edge cache."),
            new("passes", "It passes: Cloudflare still answers with the cached page", false, "That's what the GUID in v prevents."),
            new("tcp", "It passes: the TCP connection to Cloudflare succeeds", false, "The check sends a GET and wants a success status, because a connection to a CDN always succeeds.")
        ]));

    public static readonly GuideStop Registration = new("registration", "Settings and caching", BitIconName.Settings, "Missing settings, and results reused",
        "A check without its settings says so; a healthy result is reused for a while.",
        [
            new GuideText($"In Development, {LoggingFacts.ListOf(LoggingFacts.OnlyWhenSetInDevelopment)} are registered only when their settings are present. In any other environment they are always registered, and one without its settings says \"... is not configured\", which `/bitfabric/v1/health` marks `isNotConfigured`: a monitor shows it as a setup gap rather than a failing dependency."),
            new GuideList(
                $"A missing setting reports Healthy, as the app works without it, so `/health` stays Healthy, except {LoggingFacts.ListOf(LoggingFacts.DegradedWhenNotSet)}, which report Degraded: important flows rely on SMS, and a quick test of the app doesn't show the others aren't working, so a deployment that forgot their settings gets noticed.",
                "If your project doesn't use one of them, remove its code, check included.",
                //#if (signalR == true)
                "`azureSignalR` is registered only when `Azure:SignalR:ConnectionString` is set, in every environment: without it the app serves SignalR itself and live updates keep working, so it's a choice rather than a gap.",
                //#endif
                "`otlp` and `aspireDashboard` are registered only when their settings are set, in every environment: a deployment may send its telemetry only to Application Insights or Sentry, and only a Docker Compose deployment has an Aspire dashboard next to it."),
            new GuideText("Almost every check that calls a third party is registered with `AddCachedCheck`, which reuses a healthy result for a while. That keeps load balancer probes from turning into paid calls or repeated sign-ins:"),
            new GuideTable(["A healthy result is reused for", "Checks"], LoggingFacts.CacheRows),
            new GuideList(
                "Probes that arrive together share one run.",
                "A failing result is never reused, so each probe checks again and a recovery shows up right away.",
                "`/bitfabric/v1/health` reports a reused result with its own run's `duration` rather than the cache lookup's, when that run was (`verifiedAt`) and how long a result is reused (`cacheDuration`).")
        ],
        new("missing", "A Production deployment forgot the Twilio settings. What does /health answer?",
        [
            new("degraded", "Degraded, with sms saying it's not configured", true, "sms is one of the stand-ins that report Degraded, so the gap gets noticed."),
            new("healthy", "Healthy: the app works without SMS", false, "That's the other stand-ins; important flows rely on SMS, so it reports Degraded."),
            new("absent", "Healthy, as sms isn't registered without settings", false, "That's Development; elsewhere it's always registered.")
        ]));

    public static readonly GuideStop Own = new("own", "Your own check", BitIconName.Add, "Adding a check of your own",
        "Decide what it reports, tag it, describe it, and name what it talks to.",
        [
            new GuideText("Anything you add that can fail on its own, a service, a job, a queue, a site, gets a check of its own. The project's own registrations show each step; here is the SMS one:"),
            new GuideCode(LoggingFacts.SmsCheck),
            new GuideList(
                "Unhealthy or Degraded: anything a request path genuinely depends on should report Unhealthy; anything external should not, so register it with `AddCachedCheck`, which also bounds it with a timeout.",
                "A category, one of `HealthCheckCategories` (`Platform`, `Messaging`, `Identity`, `AI`, `Integrations`, `Websites`) as a tag, which `/bitfabric/v1/health` reports as the entry's `category`, so a monitor groups a check it doesn't know by name. A category of your own works too: `category:<Name>`.",
                "`Describe(name, title, iconName, about)` gives the entry its `title`, `iconName` (a `BitIconName`, like `Money`) and `about`, what a pass proves, kept in `HealthCheckDescriptions`; one described nowhere is reported under its registration name, with its category's icon.",
                "`TalksTo` names what it talks to: `provider` (a short name, such as `Twilio` or `OpenAI`), `host` (the host name alone) and, for an AI check, `model`, so a monitor shows what lies behind a part, like the mail server behind Email."),
            new GuideText("A payment gateway, worked the same way. The check itself is a plain ASP.NET Core `IHealthCheck` that asks the provider something cheap; a failure gets the registration's status, Degraded here:"),
            new GuideCode(LoggingFacts.OwnCheck),
            new GuideCallout(true, "Names only", "Never put a key, a connection string, a user name or a query string in what `TalksTo` reports: pass a host read from a setting through `HealthCheckDependency.HostOf`, which keeps the host name alone. The stand-in of a check whose settings are missing names nothing. Like the rest of the report, only a signed-in user with the Operations feature, or an app that user approved with the `bitfabric` scope, reads them.")
        ],
        new("own", "Your payment gateway charges for every call. How do you register its check?",
        [
            new("cached", "AddCachedCheck, tagged Integrations, so it's Degraded on failure and reused while healthy", true, "Probes stop costing a call each, and an outage doesn't drain the instance."),
            new("plain", "AddCheck with no failure status", false, "It would be Unhealthy on failure, taking the instance out over a provider's outage, and paid on every probe."),
            new("live", "Tag it \"live\" so /alive runs it", false, "Liveness is for whether the process itself is stuck; a failing provider would get the app restarted.")
        ]));

    public static readonly GuideStop Beyond = new("beyond", "Beyond the checks", BitIconName.Ringer, "Telling users, and proving a delivery",
        "A status page notice for users, the Hangfire dashboard, and test messages.",
        [
            new GuideText("The app tells its own users when its status page reports a problem, on the web and in the native apps alike. Put the address of the page's `summary.json` in `StatusPageSummaryUrl`, in Client.Core's `appsettings.json` or, for a deployment, in the environment's `STATUS_PAGE_SUMMARY_URL` variable, which the CD workflow writes into every app it builds. bit Fabric's status page serves one at `https://api.bitfabric.co/api/v1/PublicStatus/Summary/<page>`, and other status page services in the same Atlassian Statuspage shape."),
            new GuideList(
                "`StatusPageNotice` asks it five seconds after the app opens, off the startup path; again when the app comes back after five minutes or more in the background, and when a request to the app's own server fails. It doesn't poll.",
                "It shows an unresolved incident with its latest update and step, or a planned maintenance under way or starting within a day, with a link to the page, until the user closes it; a closed notice comes back only for a new incident or update.",
                "A summary that doesn't come back is logged as an error and shows nothing. The Content-Security-Policy allows its origin. Empty, as it ships, asks nothing.",
                "BevTools' Status tab (`AppStatusPagePanel`) reads the same summary the moment it opens: the page's overall status, its components, open incidents and planned maintenance, what the notice shows the user for them, or why the read failed, with Check again."),
            new GuideText("The Hangfire dashboard is at `/hangfire`, for a user who holds `AppFeatures.System.Jobs_Manage`:"),
            new GuideCode(LoggingFacts.HangfireFilter),
            new GuideList(
                "A plain browser navigation carries only a cookie: the `access_token` cookie, which `IUserController.UpdateSession` writes with the token's own expiry when a browser app served by the server starts or signs in.",
                "So open it in the browser that runs the app; a hybrid app's web view shares no cookie jar with the system browser. BevTools' App tab has a Hangfire dashboard button for such a user, which writes the cookie again with a fresh token and opens it."),
            new GuideText("No check can prove a delivery, so `IDiagnosticController` sends test messages:"),
            new GuideList(
                //#if (notification == true)
                "`SendTestPushNotification`, to a device's subscription.",
                //#endif
                "`SendTestEmail` and `SendTestSms`, which need `Operations_View`, to the signed-in user's own address and phone number, if the account has them. They have no button: call `POST api/v1/Diagnostic/SendTestEmail` signed in, from the API reference at `/scalar` for one.",
                "`GetDeploymentConfiguration`, also `Operations_View`, returns the settings no check reports: a check proves a dependency answers, not that output caching, pre-rendering, forwarded headers, the telemetry exporters or a force-update floor are switched on. What a check covers is deliberately absent from it, and no credential is ever in it, only whether each one is set.")
        ],
        new("delivery", "A user never got their sign-in code by email, while smtp and emailDelivery are both Healthy. What do you do next?",
        [
            new("test", "Send yourself a test email with SendTestEmail", true, "A check proves the server answers, not that a message arrives; a test message does."),
            new("arrived", "Nothing: the checks pass, so the mail went out", false, "No check can prove a delivery."),
            new("restart", "Restart the server to clear the cached result", false, "A failing result is never cached; a healthy one tells you the server answered.")
        ]));

    /// <summary>The whole guide, in the order each stop builds on the last.</summary>
    public static readonly GuideStop[] Stops =
    [
        Logs,
        Activities,
        Levels,
        InApp,
        Exporters,
        Sampling,
        Dashboard,
        Endpoints,
        BitFabric,
        Checks,
        Outside,
        Registration,
        Own,
        Beyond
    ];

    /// <summary>The guide on one screen.</summary>
    public static readonly GuideRecap[] Recap =
    [
        new(BitIconName.EditNote, "Log with ILogger<T> and message templates; BeginScope adds context to every entry inside it."),
        new(BitIconName.Stopwatch, "ActivitySource.Current times operations, Meter.Current counts them; both are exported already."),
        new(BitIconName.Filter, "Each provider's section in src/Shared/appsettings.json sets what it gets; Belemetry's sets what's exported."),
        new(BitIconName.Bug, "BevTools' Logs panel shows the app's logs on any device, from the app's start."),
        new(BitIconName.Send, "An exporter is a setting: OTLP, and the others your project has, through bit Belemetry."),
        new(BitIconName.CalculatorPercentage, "Outside Development, every unexpected error and slow span is kept, the rest at 5%."),
        new(BitIconName.ViewDashboard, "The Aspire dashboard shows it all, locally and next to a Docker Compose deployment."),
        new(BitIconName.Health, "/health and /alive answer anonymously in a word; /bitfabric/v1/health is the detail, behind Operations_View."),
        new(BitIconName.PlugConnected, "bit Fabric reads /bitfabric with an OAuth token, without the failures' exceptions."),
        new(BitIconName.CheckList, "What a request needs is Unhealthy when it fails; what lies outside is Degraded, cached and bounded."),
        new(BitIconName.Globe, "Each outside check asks its provider for real, with the app's own settings, and says why it failed."),
        new(BitIconName.Settings, "A missing setting says so outside Development; a healthy result is reused, a failing one never."),
        new(BitIconName.Add, "Your own check: a category, Describe, TalksTo with names only."),
        new(BitIconName.Ringer, "A status page tells users; a test message, not a check, proves a delivery.")
    ];
}
