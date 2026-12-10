//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Logging;

/// <summary>
/// What the logging, OpenTelemetry and health checks board shows, read from the code it points at. Each part is in the
/// template's conditions of what it describes, so a project sees only its own exporters, checks and deployment. The
/// excerpts are the project's code, trimmed to the lines a block is about; a sketch for your own code says so in its file.
/// </summary>
public static class LoggingFacts
{
    public const string SharedSettingsFile = "src/Shared/appsettings.json";
    public const string TelemetryExtensionsFile = "src/Shared/Infrastructure/Extensions/BelemetryOptionsExtensions.cs";
    public const string ProcessorFile = "src/Shared/Infrastructure/Services/AppBelemetryProcessor.cs";
    public const string LoggingSamplerFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Services/AppLoggingSampler.cs";
    public const string ServerTelemetryFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/WebApplicationBuilderExtensions.cs";
    public const string EndpointsFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/Extensions/WebApplicationExtensions.cs";
    public const string HealthChecksFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string CachedCheckFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/IHealthChecksBuilderExtensions.cs";
    public const string DescriptionsFile = "src/Server/Boilerplate.Server.Shared/Infrastructure/HealthChecks/HealthCheckDescriptions.cs";
    public const string CategoriesFile = "src/Shared/Features/Diagnostic/HealthCheckCategories.cs";
    public const string OAuthResourcesFile = "src/Server/Boilerplate.Server.Api/Features/Identity/OAuth/Services/OAuthResources.cs";
    public const string ClientServicesFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Extensions/IClientCoreServiceCollectionExtensions.cs";
    public const string CoordinatorFile = "src/Client/Boilerplate.Client.Core/Components/AppClientCoordinator.cs";
    public const string StatusNoticeFile = "src/Client/Boilerplate.Client.Core/Components/Layout/StatusPageNotice.razor.cs";
    public const string HangfireFilterFile = "src/Server/Boilerplate.Server.Api/Infrastructure/RequestPipeline/HangfireDashboardAuthorizationFilter.cs";
    public const string DiagnosticControllerFile = "src/Shared/Features/Diagnostic/IDiagnosticController.cs";
    //#if (signalR == true)
    public const string ChatbotMetricsFile = "src/Server/Boilerplate.Server.Api/Features/Chatbot/ChatbotMetrics.cs";
    //#endif

    public static readonly GuideExcerpt Logger = new("A service of your own", """
        public partial class OrderService(ILogger<OrderService> logger)
        {
            public async Task Process(Guid orderId)
            {
                logger.LogInformation("Processing order {OrderId}", orderId);
                try
                {
                    // ...
                }
                catch (Exception exp)
                {
                    logger.LogError(exp, "Failed to process order {OrderId}", orderId);
                }
            }
        }
        """, [1, 5, 12]);

    public static readonly GuideExcerpt Scope = new(CoordinatorFile, """
        var data = TelemetryContext.ToDictionary();
        using var scope = authLogger.BeginScope(data);
        {
            authLogger.LogInformation("Propagating {AuthStateType} {AuthState} authentication state.",
                firstRun ? "Initial" : "Updated", user.IsAuthenticated() ? "Authenticated" : "Anonymous");
        }
        """, [2, 4]);

    public static readonly GuideExcerpt SourceAndMeter = new(TelemetryExtensionsFile, """
        public BelemetryOptions ConfigureAppTelemetry(IConfiguration configuration)
        {
            options.AddTraceSources(ActivitySource.Current.Name);
            options.AddMeters(Meter.Current.Name);
        """, [3, 4]);

    public static readonly GuideExcerpt Activity = new("A service of your own", """
        using var activity = ActivitySource.Current.StartActivity("ProcessOrder");

        try
        {
            activity?.SetTag("orderId", orderId);
            activity?.SetTag("customerId", customerId);
            // Your operation here
        }
        catch (Exception ex)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.Message);
            throw;
        }
        """, [1, 5, 11]);

    //#if (signalR == true)
    public static readonly GuideExcerpt Counter = new(ChatbotMetricsFile, """
        public static readonly UpDownCounter<long> ActiveConversations = Meter.Current.CreateUpDownCounter<long>(
            "chatbot.active_conversations", "{conversation}", "Answers of the AI chat panel being written right now.");

        // AppHub.Chatbot.cs
        ChatbotMetrics.ActiveConversations.Add(1);
        try
        {
            await foreach (var evt in services.GetRequiredService<AppChatbot>().Reply(request, connectionId, user, cancellationToken))
                yield return evt;
        }
        finally
        {
            ChatbotMetrics.ActiveConversations.Add(-1);
        }
        """, [1, 2, 5, 13]);

    public const string CounterText = "`Features/Chatbot/ChatbotMetrics.cs` counts the chatbot's answers being written and its voice calls this way, live, for the Aspire dashboard, Application Insights or any other backend to chart:";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideExcerpt Counter = new("A service of your own", """
        public static readonly UpDownCounter<long> ActiveImports = Meter.Current.CreateUpDownCounter<long>(
            "imports.active_imports", "{import}", "File imports running right now.");

        ActiveImports.Add(1);
        try
        {
            await Import(file);
        }
        finally
        {
            ActiveImports.Add(-1);
        }
        """, [1, 2, 4, 11]);

    public const string CounterText = "Create the instrument once, as a static field, then add one when the work starts and take it away in a `finally`, so a failure doesn't leave the count high:";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt LogLevels = new(SharedSettingsFile, """
        "Logging": {
            "LogLevel": {
                "Default": "Warning",
                "Microsoft.Hosting.Lifetime": "Information",
                "Microsoft.EntityFrameworkCore.Database.Command": "Information",
                "Microsoft.AspNetCore.Diagnostics.ExceptionHandlerMiddleware": "None",
                "Microsoft.Extensions.Diagnostics.HealthChecks.DefaultHealthCheckService": "Error"
            },
            "Belemetry": {
                "LogLevel": { "Default": "Warning", ... }
            },
            "BevTools": {
                "LogLevel": { "Default": "Information", "Microsoft.AspNetCore*": "Warning", ... }
            },
            ...
        }
        """, [3, 5, 10, 13]);

    public static readonly GuideExcerpt BevTools = new(ClientServicesFile, """
        var bevToolsAtStartup = AppEnvironment.IsDevelopment() || AppPlatform.IsBlazorHybrid;
        services.AddBitBevToolsLoaderServices(options =>
        {
            options.RegisterAtStartup = bevToolsAtStartup;
            // A BevTools attached on demand shows in its Logs panel what was logged before it too: a support session
            // opens it after the problem, not before.
            options.AutoStart = BevToolsAutoStart.Logs;
        """, [4, 7]);

    public const string ExportersOtlp = """
        var browserEndpoint = configuration.GetBelemetryOtlpEndpoint();
        var endpoint = configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];

        if (options.OtlpExporters.Count is 0 && (string.IsNullOrWhiteSpace(endpoint) is false || browserEndpoint is not null))
        {
            options.AddOtlpExporter(...); // OTEL_EXPORTER_OTLP_PROTOCOL and OTEL_EXPORTER_OTLP_HEADERS too
        }
        """;

    //#if (appInsights == true)
    public const string ExportersAppInsights = """


        if (options.AzureMonitorExporters.Count is 0 && string.IsNullOrWhiteSpace(configuration["ApplicationInsights:ConnectionString"]) is false)
        {
            options.AddAzureMonitorExporter(exporter => configuration.GetRequiredSection("ApplicationInsights").Bind(exporter)); // ConnectionString, MetricsExportInterval and the rest
            options.ServiceNamespace ??= AppEnvironment.Current; // [Production]/serverapi, [Test]/serverapi
        }
        """;
    //#endif

    //#if (sentry == true)
    public const string ExportersSentry = """


        if (options.SentryExporters.Count is 0 && string.IsNullOrWhiteSpace(configuration["Sentry:Dsn"]) is false)
        {
            options.AddSentryExporter(configuration["Sentry:Dsn"]!);
        }
        """;
    //#endif

    public static readonly GuideExcerpt Exporters = new(TelemetryExtensionsFile, ExportersOtlp
        //#if (appInsights == true)
        + ExportersAppInsights
        //#endif
        //#if (sentry == true)
        + ExportersSentry
        //#endif
        , [2, 4]);

    /// <summary>Each setting that turns an exporter on, what it sends there and where it points.</summary>
    public static readonly string[][] ExporterSettings =
    [
        ["`OTEL_EXPORTER_OTLP_ENDPOINT`", "Logs, traces and metrics over OTLP: the Aspire dashboard, Datadog, New Relic and the like. `OTEL_EXPORTER_OTLP_PROTOCOL` is `grpc`, `http/protobuf` (the default) or `http/json`; `OTEL_EXPORTER_OTLP_HEADERS` carries an API key."],
        ["`Belemetry:OtlpEndpoint`", "Where the page and the Windows, Android and iOS apps post over OTLP/HTTP when the servers' endpoint is out of their reach. Only an absolute http(s) address without user info, since every visitor's browser can read it."],
        //#if (appInsights == true)
        ["`ApplicationInsights:ConnectionString`", "Logs, traces and metrics to Azure Application Insights. The rest of the `ApplicationInsights` section sets the exporter too: `MetricsExportInterval` sends metrics every five minutes, while the Aspire dashboard keeps its minute."],
        //#endif
        //#if (sentry == true)
        ["`Sentry:Dsn`", "Errors to Sentry, as Issues."],
        //#endif
    ];

    public static readonly GuideExcerpt Sampling = new(ProcessorFile, """
        public const double SamplingRatio = 0.05;

        bool isFailed = span.Status == BelemetryStatusCode.Error;
        var wasSlow = span.Duration > TimeSpan.FromSeconds(1) && span.Attributes.GetString("job.type") is null;

        // 5% of everything but unexpected errors and slow spans
        if ((isFailed is false || IsKnownOrTransient(span.Attributes)) && wasSlow is false)
        {
            if (BelemetrySampler.ShouldSample(span.TraceId, SamplingRatio) is false)
                return false;

            span.SamplingRatio = Math.Min(span.SamplingRatio, SamplingRatio);
        }
        """, [1, 4, 7, 9, 12]);

    public static readonly GuideExcerpt Endpoints = new(EndpointsFile, """
        // All health checks must pass for app to be considered ready to accept traffic after starting
        healthChecks.MapHealthChecks("/health", new()
        {
            Predicate = _ => true
        });

        // Only health checks tagged with the "live" tag must pass for app to be considered alive
        healthChecks.MapHealthChecks("/alive", new()
        {
            Predicate = static res => res.Tags.Contains("live")
        });
        """, [2, 4, 8, 10]);

    public static readonly GuideExcerpt BitFabricResource = new(OAuthResourcesFile, """
        // The feature alone at the endpoints, where a signed-in user's own session reads them; minting a token that reads
        // them unattended takes two factor. A token never gets the failures' error texts (See BuildHealthReport).
        new(BitFabricPath, [OAuthScopes.BitFabric], [AppFeatures.System.Operations_View], [AuthPolicies.TFA_ENABLED])
        """, [3]);

    public static readonly GuideExcerpt PlatformChecks = new(HealthChecksFile, """
        var healthChecksBuilder = builder.AddDefaultHealthChecks() // binStorage, tagged "live"
            .AddDbContextCheck<AppDbContext>(tags: [HealthCheckCategories.Platform])
            .AddHangfire(setup => setup.MinimumAvailableServers = 1, tags: [HealthCheckCategories.Platform])
            .AddCheck<AppCertificateHealthCheck>("appCertificate", tags: [HealthCheckCategories.Platform])
            // Remote dependencies from here on are bounded and report Degraded, which keeps `/health` at 200
            .AddCachedCheck("fileStorage", HealthCheckCategories.Platform, sp => ..., cacheDuration: TimeSpan.FromSeconds(30), timeout: TimeSpan.FromSeconds(5))
        """, [2, 3, 4, 6]);

    public static readonly GuideExcerpt SmsCheck = new(HealthChecksFile, """
        AddCachedCheckIfConfigured("sms", HealthCheckCategories.Messaging, appSettings.Sms?.Configured is true, "Sms",
            sp => ActivatorUtilities.CreateInstance<TwilioHealthCheck>(sp), cacheDuration: TimeSpan.FromSeconds(30), timeout: TimeSpan.FromSeconds(5),
            degradedWhenNotConfigured: true);
        healthChecksBuilder.TalksTo("sms", "Twilio", "api.twilio.com");
        """, [1, 3, 4]);

    public static readonly GuideExcerpt OwnCheck = new("AddServerApiHealthChecks, a check of your own", """
        healthChecksBuilder.AddCachedCheck("paymentGateway", HealthCheckCategories.Integrations,
                sp => ActivatorUtilities.CreateInstance<PaymentGatewayHealthCheck>(sp),
                cacheDuration: TimeSpan.FromMinutes(5), timeout: TimeSpan.FromSeconds(10))
            .Describe("paymentGateway", "Payment gateway", "Money", "Authorizes and voids a one cent payment.")
            .TalksTo("paymentGateway", "Stripe", "api.stripe.com");

        public class PaymentGatewayHealthCheck(IHttpClientFactory httpClientFactory) : IHealthCheck
        {
            public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
            {
                // A cheap call that only passes with the app's real settings
                return HealthCheckResult.Healthy();
            }
        }
        """, [1, 4, 5, 7]);

    public static readonly GuideExcerpt HangfireFilter = new(HangfireFilterFile, """
        public bool Authorize([NotNull] DashboardContext context)
        {
            return context.GetHttpContext().User.HasClaim(AppClaimTypes.FEATURES, AppFeatures.System.Jobs_Manage);
        }
        """, [3]);

    /// <summary>The exporters a project has, by name.</summary>
    public static readonly string[] ExporterNames =
    [
        "OTLP",
        //#if (appInsights == true)
        "Application Insights",
        //#endif
        //#if (sentry == true)
        "Sentry (errors only)",
        //#endif
    ];

    /// <summary>The checks that, in Development, are registered only once their settings are there.</summary>
    public static readonly string[] OnlyWhenSetInDevelopment =
    [
        "`sms`",
        "`keycloakIdentity`",
        //#if (cloudflare == true)
        "`cloudflare`",
        //#endif
        //#if (sentry == true)
        "`sentry`",
        //#endif
        "`entraId`", "`appleSignIn`", "`googleSignIn`", "`gitHubSignIn`", "`twitterSignIn`", "`facebookSignIn`",
        //#if (notification == true)
        "`webPush`", "`firebase`", "`apns`",
        //#endif
        //#if (appInsights == true)
        "`appInsights`",
        //#endif
        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
        "the AI checks",
        //#endif
    ];

    /// <summary>The checks whose missing settings report Degraded rather than Healthy.</summary>
    public static readonly string[] DegradedWhenNotSet =
    [
        "`sms`",
        //#if (cloudflare == true)
        "`cloudflare`",
        //#endif
        //#if (sentry == true)
        "`sentry`",
        //#endif
        //#if (appInsights == true)
        "`appInsights`",
        //#endif
    ];

    public static string ListOf(string[] items) => items.Length switch
    {
        1 => items[0],
        _ => $"{string.Join(", ", items[..^1])} and {items[^1]}"
    };

    /// <summary>The platform checks: what a request depends on, Unhealthy when they fail.</summary>
    public static readonly string[][] PlatformRows =
    [
        ["`binStorage`", "At least 2 GB free on the disk. The only check tagged `live`, from `AddDefaultHealthChecks`.", "Unhealthy"],
        ["`AppDbContext`", "Opens a connection to the database.", "Unhealthy"],
        ["`hangfire`", "At least one Hangfire server is running.", "Unhealthy"],
        ["`appCertificate`", "The AppCertificate's validity period. Token signing and Data Protection keep using an expired one without complaint, so this check is the only thing that reports it.", "Degraded within 30 days of expiry, Unhealthy once expired"],
        //#if (redis == true)
        ["`StackExchange.Redis_redis-persistent`", "Aspire's Redis check, for Hangfire's storage and the distributed locks. Registered only where Server.Api runs, since nothing else uses it.", "Unhealthy"],
        ["`StackExchange.Redis_redis-cache`", "Aspire's Redis check for the cache. The template makes it Degraded, as FusionCache keeps serving from memory without it.", "Degraded"],
        //#endif
    ];

    /// <summary>The checks of what lies outside the app, each with a timeout, Degraded when they fail.</summary>
    public static readonly string[][] ExternalRows =
    [
        ["`fileStorage`", "Lists the blob storage.", "Platform"],
        ["`website:<address>`", "A GET to each of your other sites in `HealthChecks:Websites` has to end, after its redirects, in a success status.", "Websites"],
        ["`otlp`", "Sends an empty log export, which carries no telemetry, where Belemetry sends the app's logs. A wrong API key header (401, or a grpc-status other than 0) and an unreachable collector fail it.", "Integrations"],
        ["`aspireDashboard`", "Lists the resources of the dashboard's telemetry API with `AspireDashboard:ApiKey`, the call the dev MCP's telemetry tools make. A key the dashboard refuses fails it.", "Integrations"],
        //#if (appInsights == true)
        ["`appInsights`", "Posts an envelope without data, which Application Insights refuses without storing anything, to the ingestion endpoint of `ApplicationInsights:ConnectionString`. An unknown instrumentation key, throttling and a resource that only accepts Entra ID tokens fail it.", "Integrations"],
        //#endif
        //#if (sentry == true)
        ["`sentry`", "Posts an empty client report, which creates no event, to the envelope endpoint of `Sentry:Dsn`. Fails when Sentry rejects the key or the project, or drops the app's errors over a quota or rate limit.", "Integrations"],
        //#endif
        //#if (cloudflare == true)
        ["`cloudflare`", "Purges a cache tag nothing carries, through the same call content changes use.", "Platform"],
        //#endif
        ["`smtp`", "Connects, runs STARTTLS when `EnableSsl` is on, signs in when credentials are set, then quits without sending.", "Messaging"],
        ["`emailDelivery`", "Reads the DNS of the domain of `Email:DefaultFromEmail` for SPF and DMARC, so it needs no setting of its own.", "Messaging"],
        ["`sms`", "Fetches the Twilio account and requires it to be active.", "Messaging"],
        //#if (signalR == true)
        ["`azureSignalR`", "Calls the service's health API, and with an `AccessKey` also a signed user lookup. Only 200 or 404 passes; a wrong key answers 401.", "Messaging"],
        //#endif
        //#if (notification == true)
        ["`webPush`", "Sends a web push signed with the VAPID keys to a subscription FCM, Chrome's push service, never issued. FCM checks the signature first, so \"subscription expired\" (410) is a pass; a public key of another private key, a server clock that is off or an unreachable FCM fails it. Mozilla's and Apple's push services aren't asked: they don't check the signature first.", "Messaging"],
        ["`firebase`, `apns`", "Send to a device token that doesn't exist: both reject the token only after they accept the credentials, so a token error is a pass. Outside Development, `apns` reports Degraded while `AdsPushAPNS:EnvironmentType` is `Development`, the sandbox, from which TestFlight and App Store installs get no push.", "Messaging"],
        //#endif
        ["`keycloakIdentity`", "Reads Keycloak's discovery document.", "Identity"],
        ["`entraId`", "Reads the tenant's discovery document, then asks for an app-only token, sending the secret only to an https token endpoint on the authority's own origin. Only a token, `invalid_scope` or `invalid_resource` passes, so an unknown client id, a wrong secret and throttling fail it.", "Identity"],
        ["`appleSignIn`", "Signs the client secret with `Authentication:Apple:PrivateKey`, or else `AppleAuthKey.p8`, so a missing or broken key fails it, and makes sure Apple is reachable. Apple checks the code before the client, so the secret itself can't be verified.", "Identity"],
        ["`googleSignIn`, `gitHubSignIn`", "Redeem an authorization code that doesn't exist with the app's client id and secret. Both check the client first, so `invalid_grant` and `bad_verification_code` pass, while `invalid_client` and `incorrect_client_credentials` (a wrong secret) fail.", "Identity"],
        ["`twitterSignIn`, `facebookSignIn`", "Ask for an app-only token with the consumer key and secret (X) or the app id and secret (Facebook). A token passes; nothing is posted and no user is involved.", "Identity"],
        //#if (captcha == "reCaptcha")
        ["`reCaptcha`", "Makes sure siteverify answers. Google checks the response before the secret, so a wrong secret is not detected.", "Identity"],
        //#endif
        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
        ["`aiChat`", "Gets a real answer, at most 16 output tokens, from an Agent Framework agent built on the app's `IChatClient`, so it also catches exhausted quota or billing.", "AI"],
        ["`aiEmbedding`", "Embeds one word with the app's embedding generator, whichever provider is configured (OpenAI compatible or HuggingFace).", "AI"],
        //#endif
        //#if (signalR == true)
        ["`aiSpeechToText`", "Transcribes half a second of silence that the check generates.", "AI"],
        ["`aiTextToSpeech`", "Reads \"OK\" aloud with the configured voice, so a wrong voice fails it too.", "AI"],
        ["`aiRealtime`", "A call needs the browser's WebRTC offer, so it mints a client secret (`realtime/client_secrets`) for the call's session instead: free, and the provider still validates the key, model, voice and transcription settings.", "AI"],
        //#endif
    ];

    /// <summary>How long each cached check reuses a healthy result.</summary>
    public static readonly string[][] CacheRows =
    [
        ["5 minutes", "The rest: `smtp`, the sign-in checks"
            //#if (captcha == "reCaptcha")
            + ", `reCaptcha`"
            //#endif
            //#if (notification == true)
            + ", `webPush`, `firebase`, `apns`"
            //#endif
            //#if (cloudflare == true)
            + ", `cloudflare`"
            //#endif
            //#if (sentry == true)
            + ", `sentry`"
            //#endif
            //#if (appInsights == true)
            + ", `appInsights`"
            //#endif
            //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
            + ", the AI checks"
            //#endif
        ],
        ["1 minute", "`otlp`, `aspireDashboard`"
            //#if (signalR == true)
            + ", `azureSignalR`"
            //#endif
        ],
        ["30 seconds", "`website:<address>`, `fileStorage` and `sms`: one call for every monitor reading in a half minute"],
        ["30 minutes", "`emailDelivery`, whose DNS lookups also keep each answer for its TTL"],
        ["Never cached", "`binStorage`, `AppDbContext`, `hangfire`, `appCertificate`, `keycloakIdentity`"]
    ];

    public static readonly BoardSource[] Sources =
    [
        new(SharedSettingsFile),
        new(TelemetryExtensionsFile),
        new(ServerTelemetryFile),
        new(ProcessorFile),
        new(LoggingSamplerFile),
        new(ClientServicesFile),
        new(CoordinatorFile),
        //#if (signalR == true)
        new(ChatbotMetricsFile),
        //#endif
        new(EndpointsFile),
        new(HealthChecksFile),
        new(CachedCheckFile),
        new(DescriptionsFile),
        new(CategoriesFile),
        new(OAuthResourcesFile),
        new(StatusNoticeFile),
        new(HangfireFilterFile),
        new(DiagnosticControllerFile)
    ];
}
