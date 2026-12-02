# Stage 15: Logging, OpenTelemetry and Health Checks

Welcome to Stage 15! In this stage, you'll learn about the comprehensive logging, observability, and health monitoring infrastructure built into the Boilerplate project.

---

## Table of Contents

1. [ILogger for Errors, Warnings, and Information](#ilogger-for-errors-warnings-and-information)
2. [Activity and Meter for Tracking Operations](#activity-and-meter-for-tracking-operations)
3. [Logging Configuration](#logging-configuration)
4. [In-App Diagnostic Logger](#in-app-diagnostic-logger)
5. [Integration with Sentry and Azure Application Insights](#integration-with-sentry-and-azure-application-insights)
6. [Aspire Dashboard](#aspire-dashboard)
7. [Health Checks](#health-checks)

---

## 1. ILogger for Errors, Warnings, and Information

The project uses **`ILogger<T>`** from `Microsoft.Extensions.Logging` for structured logging throughout the application.

### Basic Usage

```csharp
[AutoInject] private ILogger<MyService> logger = default!;

public async Task ProcessData()
{
    logger.LogInformation("Processing started");
    
    try
    {
        // Your code here
        logger.LogWarning("Something unusual happened");
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Failed to process data");
    }
}
```

### Structured Logging with Scopes

For adding contextual information to logs, use **`BeginScope`**:

```csharp
var data = new Dictionary<string, object?>
{
    { "UserId", userId },
    { "OrderId", orderId },
    { "Culture", CultureInfo.CurrentUICulture.Name }
};

using var scope = logger.BeginScope(data);
logger.LogError(exception, "Order processing failed");
```

---

## 2. Activity and Meter for Tracking Operations

For tracking **operation count and duration**, the project uses **OpenTelemetry's ActivitySource**.

### ActivitySource

### Using Activities to Track Operations

```csharp
using var activity = ActivitySource.Current.StartActivity("ProcessOrder");

try
{
    // Your operation here
    activity?.SetTag("orderId", orderId);
    activity?.SetTag("customerId", customerId);
}
catch (Exception ex)
{
    activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
    throw;
}
```

### Using Meters for Count Metrics
For tracking **count metrics** (e.g., number of ongoing operations), use **OpenTelemetry's Meter**:

```csharp
// Define a counter at class level
public static readonly UpDownCounter<long> ActiveConversations =
    Meter.Current.CreateUpDownCounter<long>(
        "chatbot.active_conversations",
        "{conversation}",
        "Answers of the AI chat panel being written right now.");

// Increment when operation starts
ActiveConversations.Add(1);

try
{
    // Your long-running operation here
    await ProcessConversation();
}
finally
{
    // Decrement when operation completes
    ActiveConversations.Add(-1);
}
```

This pattern is used in `Features/Chatbot/ChatbotMetrics.cs` to track active chatbot conversations and voice calls in real-time, which can be monitored in the Aspire Dashboard, Azure Application Insights, or other observability tools. Name instruments the OpenTelemetry way: a lowercase `area.thing` name, `active_` for a count of things in progress, and the unit in curly braces (`{conversation}`, `{call}`).

### AI token usage

Every `IChatClient`, embedding generator and speech client registered with `.UseOpenTelemetry()` records `gen_ai.client.token.usage` (meter `Experimental.Microsoft.Extensions.AI`) with `gen_ai.token.type` set to `input` or `output`. `ChatbotMetrics` adds what those clients can't see to the same instrument: voice calls (`gen_ai.operation.name` = `realtime`), and the `input_text`, `input_audio`, `input_image`, `input_cached`, `output_text`, `output_audio` and `output_reasoning` split the bill depends on. Token types overlap (`input_cached` is part of `input_text`), so filter by one `gen_ai.token.type` before summing.

### Benefits

- **Duration Tracking**: Automatically measures how long operations take
- **Distributed Tracing**: Tracks requests across multiple services
- **Performance Insights**: Identifies bottlenecks and slow operations
- **Visualizations**: View traces in Aspire Dashboard, Application Insights, or other observability tools

---

## 3. Logging Configuration

The logging configuration is centralized in [`src/Shared/appsettings.json`](/src/Shared/appsettings.json).

### Configuration Structure

```json
{
  "ApplicationInsights": {
    "ConnectionString": null
  },
  "Sentry": {
    "Dsn": ""
  },
  "Logging": {
    "LogLevel": {
      "Default": "Warning",
      "Microsoft.Hosting.Lifetime": "Information",
      "Microsoft.EntityFrameworkCore.Database.Command": "Information",
      "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware": "None"
    },
    "Belemetry": {
      "LogLevel": {
        "Default": "Warning",
        "Microsoft.Hosting.Lifetime": "Information"
      }
    },
    "DiagnosticLogger": {
      "LogLevel": {
        "Default": "Information",
        "Microsoft.AspNetCore*": "Warning",
        "Microsoft.Hosting.Lifetime": "Information"
      }
    }
  }
}
```

### Key Configuration Sections

- **Default Log Level**: `Warning` - Only warnings and above are logged by default
- **EF Core Commands**: `Information` - Shows SQL queries in logs (useful for debugging)
- **Belemetry**: What reaches OTLP and Application Insights, `Warning` level (Sentry takes errors only)
- **DiagnosticLogger**: `Information` level for the recent entries the chatbot's `CheckLastError` tool reads
- **BevTools**: `Information` level for the Logs panel of the in-app dev tools
- **Console**: Logs to device log/logcat on mobile platforms

---

## 4. Logs in the App

What the app logs can be read **inside the app**, on any device and in every environment, in the **Logs** panel of [bit BevTools](/.docs/23-%20In-App%20Dev%20Tools.md), the app's in-app dev tools. Tap 7 times on the empty space of the header, or press `Ctrl+Shift+D`, then open **Logs**: entries filter by text, `/regex/`, `level:warning`, `category:` and `trace:`, and each one opens with its exception, scopes and trace id.

- The `BevTools` section of `Logging` decides what the panel gets, `Information` and above by default.
- In the browser outside Development, BevTools itself is downloaded the first time it is opened, but `BevToolsAutoStart.Logs` keeps what was logged from the app's start, so the panel shows what happened before the support session began.
- The `DiagnosticLogger` provider keeps the recent entries in memory as well, on the client runtimes (Blazor WebAssembly, MAUI, Windows) in every environment and on a Blazor Server host in Development only. With `signalR`, the chatbot's `CheckLastError` tool reads the device's last error from it (`SharedAppMessages.UPLOAD_LAST_ERROR`).

---

## 5. Supported telemetry platforms:

### 🖥️ Server Applications

Every project sends its telemetry through [bit Belemetry](https://github.com/bitfoundation/bitplatform/tree/develop/src/Utilities/Belemetry): logs, traces and metrics over OTLP (the Aspire dashboard, Datadog, New Relic etc.) and to Azure Application Insights, and errors to Sentry as Issues. [`ConfigureAppTelemetry`](../src/Shared/Infrastructure/Extensions/BelemetryOptionsExtensions.cs) adds each exporter whose setting is there: `OTEL_EXPORTER_OTLP_ENDPOINT`, `ApplicationInsights:ConnectionString` or `Sentry:Dsn`.

<!--#if (appInsights == true)-->
The CD builds every app with the `APPLICATION_INSIGHTS_CONNECTION_STRING` secret as `ApplicationInsights:ConnectionString`, the server and the clients alike, since the clients read no setting at run time. Application Insights tells apps apart by their cloud role, which is the environment and the service name (`[Production]/serverapi`, `[Test]/Boilerplate.Client.Web`), so Test and Production can share a resource; OTLP backends get the environment as `deployment.environment.name` (See `ConfigureAppTelemetry`).
<!--#endif-->

* **Server.Api** and **Server.Web**

    Requests, EF Core commands, Hangfire jobs, HttpClient calls and FusionCache, besides the app's own logs, activities and meters.
    Its metrics also carry what ASP.NET Core measures on its own: request durations by route and status, live SignalR
    connections, Identity's sign-ins, sign-ups and token checks, and authentication and authorization results (See
    `ConfigureTelemetry` in `WebApplicationBuilderExtensions.cs`).

    **Sampling** is enabled to reduce costs: unknown/unhandled exceptions and slow activities are always captured (100%), while known/transient exceptions, warnings, and info logs are sampled at **5%**. See [`AppBelemetryProcessor.cs`](../src/Shared/Infrastructure/Services/AppBelemetryProcessor.cs) and [`AppLoggingSampler.cs`](../src/Server/Boilerplate.Server.Shared/Infrastructure/Services/AppLoggingSampler.cs).

### 📱 Client Applications

* **Client.Web**, **Client.Windows** and **Client.Maui**

    The page's own telemetry (page views, clicks, web vitals, JavaScript errors and fetch calls), besides the app's .NET logs, traces and metrics. Page views, clicks, sessions and the ids that recognize a device wait for the Analytics consent (See `ConsentService`). A deployment's dashboard gets it through `Belemetry:OtlpEndpoint` (See In a Deployment, below).

    **Sampling** follows the servers' rule, through the same `AppBelemetryProcessor`, which the clients add where they run on the device: unexpected errors and spans slower than a second are kept, while known/transient exceptions, the other logs and the other spans are kept at **5%**, decided on the trace id, so a kept request keeps its client and server spans together. Each kept item carries its ratio, so OTLP backends and Application Insights count it for the ones dropped. `ClientExceptionHandlerBase` marks the entry it logs for a known or transient exception, as `ApiServerExceptionHandler` marks the request's span. In the browser, the page's own telemetry goes from the page to the exporters whole: Belemetry samples it only by whole sessions, which would drop their errors too ([bitplatform#15573](https://github.com/bitfoundation/bitplatform/issues/15573) asks for a sampler there that keeps them). In the Windows, Android and iOS apps it passes through the processor like the rest.

    Client.Maui also runs `Sentry.Maui`, for crashes only: Belemetry's Sentry exporter sends every other error, as in the other projects.

---

## 6. Aspire Dashboard

The **.NET Aspire Dashboard** provides a unified view of all logs, traces, and metrics.

### What is Aspire Dashboard?

The Aspire Dashboard is a web-based UI that displays:
- **Logs**: All logged messages from all services
- **Traces**: Distributed traces showing request flow across services
- **Metrics**: Performance metrics (CPU, memory, request rates, custom metrics)
- **Resources**: Overview of all running services and their health

### Accessing the Dashboard

When running the project with .NET Aspire (via `Boilerplate.Server.AppHost`), the dashboard is automatically available at:

```
https://localhost:2030
```

### Key Features

- **Real-time Updates**: See logs and traces as they happen
- **Advanced Filtering**: Filter logs by level, category, service, time range
- **Trace Visualization**: See how requests flow through your system
- **Performance Analysis**: Identify slow operations and bottlenecks

### In a Deployment

A Docker Compose deployment runs the dashboard next to the apps, on the server's loopback (`.github/agents/deploy.agent.md`
says how to open it). It keeps its telemetry in SQLite on a volume, so a restart or a deployment doesn't lose it, and
holds 100,000 logs and 100,000 traces at most. Outside Development the servers and the apps send it about 5% of their
ordinary logs and fast successful spans, and every unexpected error and every span slower than a second, though not
always the rest of its trace (`AppLoggingSampler` and `AppBelemetryProcessor`).

The app's pages, its Windows, Android and iOS apps and the landing page send the dashboard their errors, and their logs
and traces once the user consents. They can't reach the gRPC endpoint the servers use inside the Compose network, so
they post over OTLP/HTTP to `Belemetry:OtlpEndpoint` instead: the CD builds the app with the web app's own address
there, which Server.Web's pages, Blazor Server's included, get as Belemetry's `BrowserEndpoint`, and the deploy job gives
the landing page its own. The tunnel (or Caddy, without Cloudflare) sends `/v1/traces`, `/v1/logs` and `/v1/metrics` on
both hostnames to the dashboard's OTLP/HTTP port. Anyone can post telemetry to it, as with an Application Insights
connection string or a Sentry DSN in a page; the dashboard's pages and its API keep their token and key.

dev-mcp's `ListLogs`, `ListTraces` and `GetTrace` read it through the dashboard's telemetry API, at `AspireDashboard:Url`
with the key in `AspireDashboard:ApiKey`. The app host's publish sets both, and the deploy job makes the key, and the
token the dashboard's sign-in page asks for, on the first deployment.

---

## 8. Health Checks

The project includes **health check endpoints** to monitor application health.

### Available Endpoints

1. **`/health`** - readiness. Runs every registered check, and returns 503 only when one of them reports Unhealthy.
2. **`/alive`** - liveness. Runs only the checks tagged `"live"`, which today is the disk-space check alone.
3. **`/bitfabric/v1/health`** - the detailed report, which [bit Fabric](https://bitfabric.co)'s monitoring reads. It keeps the HealthChecks UI
   format and adds each check's failure status, timeout, category, whether it only misses its settings (`isNotConfigured`)
   and full exception, plus the time of the report. It also says
   which build answered and since when: `applicationVersion` (the informational version, which ends with the commit
   in a Release build), `instanceName` (the machine name) and `startedAt` (when the process started, in UTC), so a
   monitor that polls it can mark deployments and restarts, instance by instance. And `projectId`, the id in the
   project's `bit.json`, which the build reads, so a monitor knows which project the app is: it is served only here,
   never on an anonymous address, as only the app's own admins and the monitor one of them approved read it. It needs the
   `AppFeatures.System.Operations_View` feature, which only global admins have. Like `/health`, it answers 503 when a
   check reports Unhealthy, so a monitor can go by the status code, and the report is in the body either way.

`/health` and `/alive` are mapped in **every** environment and are **anonymous**, and they answer with one word.
What bit Fabric reads lives under one prefix, `/bitfabric` (`BitFabricPaths`), each address with its version: the
report at `/bitfabric/v1/health` and the settings at `/bitfabric/v1/settings` (below), and whatever bit Fabric reads
later goes under the same prefix. The report names every dependency and carries each failure's exception (possibly a
connection string), so it is mapped everywhere but behind its feature and never cached. `/bitfabric` is an **OAuth
resource** (`OAuthResources`, RFC 8707), so bit Fabric reads it with a token of its own instead of a user's session,
minted through the same consent page as `/dev-mcp`. Granting one takes more than reading the report does: the feature
**and** a session that signed in with two factor (`GrantPolicies` on the resource's row), because that token reads the
report unattended. A token gets
the report without the exceptions, which can carry a server name or a connection string, nor the description a check
that throws takes from its exception's message; only a signed-in user's own session reads them. The resource's metadata document
(`/.well-known/oauth-protected-resource/bitfabric`, anonymous like every RFC 9728 document) lists the `bitfabric` scope and carries
`bit_template_version`, the version `bit.json` records, so bit Fabric can tell an app made from bit-bp and its version
before it asks for a token, and `bit_environment`, the environment the deployment runs as, such as Production or Test,
so bit Fabric adds it to its project under that name. A refused token request says why in `error_description`, such as a revoked approval or
a new password, so bit Fabric can tell its user. The same token reads `/bitfabric/v1/settings`: what is on and off in the deployment
(`BitFabricSettingsDto`), never a secret, a credential only as whether it is set. It says the template version and the
options the project was created with, as `bit.json` records them and the build reads them (`BitJson` in Server.Shared's
csproj); the app's version, its commit, when the instance started and the .NET it runs on; the Blazor mode,
pre-rendering, output and CDN edge caching, whether Cloudflare's cache can be purged and where the service worker's
asset list is; the Strict-Transport-Security and Content-Security-Policy headers, the rate limit policies, whether two
factor is required, passkeys and whether sign-up is open; the languages and the default one; the app's store ids
(`AppStores` in `appsettings.json`) and the minimum app versions a forced update requires; and telemetry sampling and how
much the Aspire dashboard keeps. `DeploymentConfigurationReader` builds it, and the values `GetDeploymentConfiguration`
reports too come from the same code there. Each server process answers for itself: a standalone api's answer leaves the
rendering values null, and Server.Web serves the address for its own, behind the feature alone. Every address under
`/bitfabric` carries its version, and a change that would break one comes as `v2` next to it; only the anonymous
`/health`, which says one word, and the OAuth documents, whose addresses their standards fix, have none. In the API
reference they are under the `bit Fabric` tag. Every front end also serves `/.well-known/bit-app/v1.json`, anonymously:
`server`, where `/bitfabric` and that metadata live, `front_end`, `server` when Server.Web renders the pages and `static`
for the copy in `Boilerplate.Client.Web/wwwroot/.well-known` that a statically hosted front end serves, and `manifest`,
the web app manifest with the app's name and icons. bit Fabric, given the app's address, finds the rest from there. When
you change a static front end's `ServerAddress`, change `server` in that file too, as you do the preconnect link in
`index.html`. Adding health check endpoints to a non-development
deployment has security implications (see <https://aka.ms/dotnet/aspire/healthchecks>): decide deliberately whether to
expose `/health` publicly or to restrict it to your load balancer's network, because an anonymous caller can drive the
work behind it. `/health` and `/alive` responses are output-cached for 10 seconds, but that cache does not apply to a
failing (non-200) response.

The app has no page of its own that shows this report. For a deployed app, register it at
[bitfabric.co](https://bitfabric.co): bit Fabric connects through OAuth with the `bitfabric` scope, which a user
holding `Operations_View` grants from a session that signed in with two factor, and reads `/bitfabric/v1/health` and
`/bitfabric/v1/settings` from then on. The consent page shows the scope as "bit Fabric", access that turns on bit
Fabric's features for the project, with what it covers today listed under it: the report, without the failures' error
texts, and the settings. Named for bit Fabric rather than one of its jobs, it stays one approval: whatever bit Fabric
reads later comes under it. bit Fabric is listed under `OAuth:Clients` in the server's `appsettings.json`, with its one
redirect uri, so the consent page shows it as vouched for rather than as an application that described itself; remove
it there if you don't use bit Fabric.
To read the report yourself, open `/bitfabric/v1/health` on the server signed in with `Operations_View`, or ask the environment's
dev-mcp for `GetHealth`; the app's logs say what happened around a failure.

The app tells its own users when its status page reports a problem, on the web and in the Android, iOS and Windows apps
alike. Put the address of the page's `summary.json` in `StatusPageSummaryUrl`, in Client.Core's `appsettings.json` or,
for a deployment, in the environment's `STATUS_PAGE_SUMMARY_URL` variable, which the CD writes into every app it builds:
bit Fabric's status page serves one at `https://api.bitfabric.co/api/v1/PublicStatus/Summary/<page>`, and other status
page services in the same Atlassian Statuspage shape. [`StatusPageNotice`](/src/Client/Boilerplate.Client.Core/Components/Layout/StatusPageNotice.razor.cs)
asks it five seconds after the app opens, off the startup path; again when the app comes back after five minutes or more
in the background, and when a request to the app's own server fails; it doesn't poll. It shows an unresolved incident
with its latest update and step, or a planned maintenance under way or starting within a day, with a link to the page,
until the user closes it; a closed notice comes back only for a new incident or update. A summary that doesn't come back
is logged as an error and shows nothing. The Content-Security-Policy allows its origin. Empty, as it ships, asks nothing.
BevTools' Status tab ([`AppStatusPagePanel`](/src/Client/Boilerplate.Client.Core/Components/Layout/Diagnostic/AppStatusPagePanel.razor.cs))
reads the same summary the moment it opens and shows the page's overall status, its components, open incidents and
planned maintenance, what the notice shows the user for them, or why the read failed, with Check again to read it once more.

The **Hangfire dashboard** is at `/hangfire`, for a user who holds `AppFeatures.System.Jobs_Manage`, the claim
[`HangfireDashboardAuthorizationFilter`](/src/Server/Boilerplate.Server.Api/Infrastructure/RequestPipeline/HangfireDashboardAuthorizationFilter.cs)
checks. A plain browser navigation carries only a cookie: the `access_token` cookie, which `IUserController.UpdateSession`
writes with the token's own expiry when a browser app served by the server starts or signs in. Open it in the browser
that runs the app; a hybrid app's web view shares no cookie jar with the system browser. BevTools' **App** tab has a
**Hangfire dashboard** button for such a user, which writes the cookie again with a fresh token and opens it.

No check can prove a delivery, so `IDiagnosticController` sends test messages: `SendTestPushNotification` to a device's
subscription, and `SendTestEmail` and `SendTestSms`, which need `Operations_View` too, to the signed-in user's own address
and phone number, if the account has them. `IDiagnosticController.GetDeploymentConfiguration` - also `Operations_View` -
returns the settings no check reports: a check proves a dependency answers, not that output caching, prerendering,
forwarded headers, the telemetry exporters or a force-update floor are switched on. Whatever a check already covers is
deliberately absent from it, and no credential is ever in it - each one is a boolean saying whether it is set.

With a standalone API, `Server.Web` serves its own `/bitfabric/v1/health` (`binStorage`, `serverApi`), `/bitfabric/v1/settings` and `/deployment-configuration`,
behind the same feature, as it is a process of its own.

### Registered Checks

`AddDefaultHealthChecks` contributes the disk-space check (at least **2 GB** free), which is the only one tagged
`"live"`.

`AddServerApiHealthChecks` adds checks that report **Unhealthy** when they fail:
- **`AppDbContext`**: the database.
- **`hangfire`**: at least one running Hangfire server.
- **`appCertificate`**: the AppCertificate's validity period. It reports Degraded within 30 days of expiry and Unhealthy
  once the certificate has expired. Token signing and Data Protection keep using an expired certificate without complaint,
  so this check is the only thing that reports it.

It also adds checks for remote dependencies. Each one has a timeout and reports **Degraded** rather than Unhealthy, so a
provider outage does not take an otherwise healthy instance out of the load balancer:
- **`fileStorage`**: the blob storage.
- **`website:<address>`**: one check for each of your other sites, listed in `HealthChecks:Websites`, such as the landing
  page, a blog on WordPress or the docs, so bit Fabric reading `/bitfabric/v1/health` watches them along with the app, with an entry
  for each. Each one gets a GET that has to end, after its redirects, in a success status: behind a CDN
  such as Cloudflare a TCP connection succeeds whatever state the site is in. It gets 10 seconds, so a site that hangs
  can't hold `/health` past a monitor's timeout. A check that failed says what went wrong in its description: its status
  code, a Cloudflare challenge, a name that doesn't resolve, a TLS or connection error, or no answer in time. A bare host is
  requested over https. Each request carries `v` with a new GUID in its query, so a CDN's edge cache can't answer for a
  site that is down; set `HealthChecks:BypassWebsitesCache` to false to request the addresses as they are. List them in `appsettings.json`, or as one value separated by commas or spaces, which a single
  environment variable carries (`HealthChecks__Websites`), and so does one GitHub variable of the deployment. With none
  listed there's no entry, as the check is optional.
- **`otlp`**: sends an empty log export, which carries no telemetry, where Belemetry sends the app's logs:
  `OTEL_EXPORTER_OTLP_LOGS_ENDPOINT` or `OTEL_EXPORTER_OTLP_ENDPOINT` with `OTEL_EXPORTER_OTLP_PROTOCOL` and
  `OTEL_EXPORTER_OTLP_HEADERS`, or `Belemetry:OtlpEndpoint` when only that is set. A wrong API key header (401, or a
  grpc-status other than 0) and an unreachable collector fail it.
- **`aspireDashboard`**: lists the resources of the dashboard's telemetry API with `AspireDashboard:ApiKey`, the call the
  dev MCP's telemetry tools make. A key the dashboard refuses fails it.
<!--#if (appInsights == true)-->
- **`appInsights`**: posts an envelope without data, which Application Insights refuses without storing anything, to the
  ingestion endpoint of `ApplicationInsights:ConnectionString`. An unknown instrumentation key ("Invalid instrumentation
  key"), throttling and a resource that only accepts Entra ID tokens fail it.
<!--#endif-->
- **`smtp`**: connects, runs STARTTLS when `EnableSsl` is on, signs in when credentials are set, then quits without sending.
- **`emailDelivery`**: reads the DNS of the domain of `Email:DefaultFromEmail`, the address every mail is sent from, so it
  needs no setting of its own. Without an SPF record, with one that ends in `+all` (any server may send as the domain),
  or without one DMARC record with a policy at `_dmarc.<domain>` or at its organizational domain (two of them, or one
  without `p`, and receivers apply none), Gmail, Outlook and Yahoo put the app's mail, sign-in codes and magic links
  included, in spam or drop it, so the check reports Degraded. DKIM's selector is the sending service's choice, so DKIM
  is only looked up at the selectors Google Workspace, Microsoft 365, Azure Communication Services, SendGrid, Mailjet,
  Mandrill and Resend use for
  every customer, and reported in the entry's data without changing its status, even when the lookup fails. With Sign in with Apple configured, the data also notes that mail to Apple's private relay
  (`privaterelay.appleid.com`) only arrives once the domain is registered with Apple, which no API can confirm. The
  check is left out where mail is caught rather than delivered: the shared ethereal.email mailbox, or a loopback SMTP
  server such as Mailpit in development.
- **`sms`**: fetches the Twilio account and requires it to be active.
- **`keycloakIdentity`**: reads Keycloak's discovery document.
<!--#if (cloudflare == true)-->
- **`cloudflare`**: purges a cache tag nothing carries, through the same call content changes use.
<!--#endif-->
<!--#if (sentry == true)-->
- **`sentry`**: posts an empty client report, which creates no event, to the envelope endpoint of `Sentry:Dsn`. It fails
  when Sentry rejects the key or the project, and when Sentry is dropping the app's errors over a quota or rate limit.
<!--#endif-->
- **`entraId`**: reads the tenant's discovery document, then asks for an app-only token, sending the secret only to an
  https token endpoint on the authority's own origin. Only a token, `invalid_scope` or `invalid_resource` passes, so
  `unauthorized_client` (unknown client id), `invalid_client` (wrong secret) and throttling all fail the check.
- **`appleSignIn`**: signs the client secret with `Authentication:Apple:PrivateKey`, or else `AppleAuthKey.p8` (so a
  missing or broken key fails the check), and
  makes sure Apple is reachable. Apple checks the authorization code before the client, so the secret itself can't be
  verified.
- **`googleSignIn`** and **`gitHubSignIn`**: redeem an authorization code that doesn't exist with the app's client id and
  secret. Both check the client first, so `invalid_grant` (Google) and `bad_verification_code` (GitHub) pass, while
  `invalid_client` and `incorrect_client_credentials` (a wrong secret) fail.
- **`twitterSignIn`** and **`facebookSignIn`**: ask for an app-only token with the consumer key and secret (X) or the app
  id and secret (Facebook). A token passes; nothing is posted and no user is involved.
- **`reCaptcha`**: makes sure siteverify answers. Google checks the response before the secret, so a wrong secret is not
  detected.
- **`azureSignalR`**: calls the service's health API, and with an `AccessKey` it also makes a signed user lookup. Only
  200 or 404 passes; a wrong key answers 401.
- **`webPush`**: sends a web push signed with the VAPID keys to a subscription that FCM, the push service Chrome uses,
  never issued. FCM checks the signature first, so "subscription expired" (410) means the check passed, while a public key
  of another private key, a server clock that is off or an unreachable FCM fails it. Mozilla's push service refuses the
  made-up subscription before it looks at the signature, and Apple's leaves some bad signatures unanswered, so neither is
  asked.
- **`firebase`** and **`apns`**: send to a device token that does not exist. Firebase and APNs reject the token only
  after they accept the credentials, so a token error means the check passed. APNs gives the same answer for a token of
  its other environment, so outside Development `apns` reports Degraded while `AdsPushAPNS:EnvironmentType` is
  `Development`, the sandbox, from which TestFlight and App Store installs get no push.
- **`aiChat`**: gets a real answer (at most 16 output tokens) from an Agent Framework agent
  built on the app's `IChatClient`, so it also catches exhausted quota or billing.
- **`aiEmbedding`**: embeds one word with the app's embedding generator, whichever provider is configured (OpenAI
  compatible or HuggingFace).
- **`aiSpeechToText`**: transcribes half a second of silence that the check generates.
- **`aiTextToSpeech`**: reads "OK" aloud with the configured voice, so a wrong voice fails the check too.
- **`aiRealtime`**: a call needs the browser's WebRTC offer, so this check mints a client secret (`realtime/client_secrets`)
  for the call's session instead. That request is free, and the provider still validates the key, model, voice and
  transcription settings.

Every AI check sends a real, minimal request through the same client the feature itself uses. A key, model, voice or
quota problem therefore shows up in the check the same way it would in the feature. Providers reject an invalid key
(401) before they look at the rest of the request.

In development, `sms`, `keycloakIdentity`,
<!--#if (cloudflare == true)-->
`cloudflare`,
<!--#endif-->
<!--#if (sentry == true)-->
`sentry`,
<!--#endif-->
`entraId`, `appleSignIn`, `googleSignIn`, `gitHubSignIn`, `twitterSignIn`, `facebookSignIn`, `webPush`, `firebase`, `apns`,
<!--#if (appInsights == true)-->
`appInsights`,
<!--#endif-->
and the AI checks are registered only when their settings are present. In any other environment they are always
registered, and one without settings says "... is not configured", and `/bitfabric/v1/health` marks its entry `isNotConfigured`, so
a monitor shows it as a setup gap rather than as a failing dependency. It reports Healthy, as the app works without it,
so `/health` stays Healthy, except `sms`,
<!--#if (cloudflare == true)-->
`cloudflare`,
<!--#endif-->
<!--#if (sentry == true)-->
`sentry`,
<!--#endif-->
<!--#if (appInsights == true)-->
`appInsights`,
<!--#endif-->
which report Degraded: important flows rely on SMS, and a quick test of the app doesn't show the others aren't working,
so a deployment that forgot their settings gets noticed. If your project doesn't use one of them, remove its code, check
included.
<!--#if (signalR == true)-->

`azureSignalR` is registered only when `Azure:SignalR:ConnectionString` is set, in every environment: without it, the
app serves SignalR itself and live updates keep working, so a missing connection string is a choice rather than a gap.
<!--#endif-->

`otlp` and `aspireDashboard` are registered only when their settings are set, in every environment: a deployment can send
its telemetry only to Application Insights or Sentry, and only a Docker Compose deployment has an Aspire dashboard next to
it, so a missing setting is a choice rather than a gap.

`smtp`, `emailDelivery`, `websites`, `webPush`, `firebase`, `apns`, `otlp`, `aspireDashboard`,
<!--#if (cloudflare == true)-->
`cloudflare`,
<!--#endif-->
<!--#if (sentry == true)-->
`sentry`,
<!--#endif-->
<!--#if (appInsights == true)-->
`appInsights`,
<!--#endif-->
the sign-in checks, `reCaptcha` and the AI checks are registered with
`AddCachedCheck`, which reuses a healthy result for 5 minutes (1 minute for `azureSignalR`, `otlp` and `aspireDashboard`, 30 seconds for `websites`, 30 minutes for
`emailDelivery`, whose DNS lookups also keep each answer for its TTL). Probes that arrive together share one run. A
failing result is never reused, so each probe checks again and a recovery shows up right away. This keeps load balancer
probes from turning into paid calls or repeated sign-ins. `/bitfabric/v1/health` reports a reused result with its own run's
`duration` rather than the cache lookup's, when that run was (`verifiedAt`) and how long a result is reused
(`cacheDuration`).

With Redis enabled, Aspire registers `StackExchange.Redis_redis-persistent` (Unhealthy) and
`StackExchange.Redis_redis-cache`. The template changes `redis-cache` to Degraded, because FusionCache keeps serving from
memory without it. `redis-persistent` is registered only where `Server.Api` runs, since nothing else uses it. With a
standalone API, `Server.Web` has only `redis-cache` and also checks the API's `/alive` endpoint (`serverApi`, Degraded).

Anything you add that a request path genuinely depends on should report Unhealthy; anything external should not.

Every check carries one of `HealthCheckCategories` (`Platform`, `Messaging`, `Identity`, `AI`, `Integrations`, `Websites`) as a tag,
which `/bitfabric/v1/health` reports as the entry's `category`, so a monitor can group a check it doesn't know by name. Tag yours
too, e.g. `tags: [HealthCheckCategories.Integrations]` for a payment gateway, a map or a CRM; a category of your own,
`category:<Name>`, works as well. Each entry also carries the check's `title`, `iconName` (a `BitIconName`) and `about`,
what a pass proves, from `HealthCheckDescriptions`, so a monitor shows it the way the app names it. Describe yours next
to its registration, e.g.
`.Describe("paymentGateway", "Payment gateway", "Money", "Authorizes and voids a one cent payment.")`; one described
nowhere is reported under its registration name, with its category's icon.

An entry also says what the check talks to, so a monitor can show what lies behind a part, such as the mail server
behind "Email": `provider` (a short name, such as `Twilio` or `OpenAI`), `host` (the host name alone) and, for an AI
check, `model`. The template's checks name theirs where they are registered, from the app's settings; name yours with
`.TalksTo("paymentGateway", "Stripe", "api.stripe.com")`. These are names only: never put a key, a connection string, a
user name or a query string in them, and pass a host read from a setting through `HealthCheckDependency.HostOf`, which
keeps only the host name. The stand-in of a check whose settings are missing names nothing. Like the rest of `/bitfabric/v1/health`,
they are read only by a signed-in user with the Operations feature, or by an app that user approved with the `bitfabric`
scope.

---

### AI Wiki

Ask your own question [here](https://bitplatform.dev/ask)

---
