//+:cnd:noEmit
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.Server.Api.Infrastructure.HealthChecks;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;
//#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection.Extensions;
//#endif

namespace Boilerplate.Tests.Features.Diagnostics;

// DoNotParallelize: some of its servers run as Production, and the environment is one for the whole process.
[TestClass, DoNotParallelize]
public class HealthReportForOperatorsTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// <c>/bitfabric/v1/health</c> is what an operator, bit Fabric or a monitor reads to learn why the app is unwell: only for
    /// whoever has the feature, never cached, with each check's reason, and telling a missing setting from a failing service.
    /// An optional service a project leaves unconfigured never makes the app look unwell.
    /// </summary>
    [TestMethod]
    public async Task HealthReportForOperators()
    {
        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
        var chatClient = new ScriptedChatClient();

        //#endif
        await using var server = new AppTestServer();

        await server.Build(
            //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
            configureTestServices: services => services.Replace(ServiceDescriptor.Singleton<IChatClient>(chatClient)),
            configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-this-test",
            //#endif
            configureTestApiAppServices: services => services.AddHealthChecks()
                .AddCheck("failing", () => HealthCheckResult.Unhealthy("Down on purpose", new InvalidOperationException("The test broke it")))
                .AddNotConfiguredCheck("signIn", HealthCheckCategories.Identity, "Authentication:Provider")
                .AddNotConfiguredCheck("paymentGateway", HealthCheckCategories.Integrations, "PaymentGateway", degraded: true)
                .AddCachedCheck("translator", HealthCheckCategories.Integrations, _ => throw new InvalidOperationException("Translator:Region is not set."), cacheDuration: TimeSpan.FromMinutes(1), timeout: TimeSpan.FromSeconds(1))
                .AddCheck("maps", () => HealthCheckResult.Degraded("Answered in 4 seconds."), tags: [HealthCheckCategories.Integrations]))
            .Start(TestContext.CancellationToken);
        //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")

        // The AI check pays for an answer, so a monitor probing every minute must not buy one each time; and a provider that
        // recovered must show on the very next probe.
        var healthCheckService = server.ApiApp.Services.GetRequiredService<HealthCheckService>();

        async Task<HealthStatus> CheckAIChat() => (await healthCheckService.CheckHealthAsync(registration => registration.Name is "aiChat", TestContext.CancellationToken)).Entries["aiChat"].Status;

        Assert.AreEqual(HealthStatus.Healthy, await CheckAIChat());
        Assert.AreEqual(HealthStatus.Healthy, await CheckAIChat());
        Assert.AreEqual(1, chatClient.Calls, "A healthy answer is reused instead of paying for another one.");

        chatClient.Failure = new HttpRequestException("insufficient_quota");
        server.ApiApp.Services.GetRequiredService<CachedHealthCheck.ResultsStore>().Clear(); // As if the cache period had passed.

        Assert.AreEqual(HealthStatus.Degraded, await CheckAIChat());
        Assert.AreEqual(HealthStatus.Degraded, await CheckAIChat());
        Assert.AreEqual(3, chatClient.Calls, "A failing answer is never reused.");

        chatClient.Failure = null;

        Assert.AreEqual(HealthStatus.Healthy, await CheckAIChat(), "A recovery shows on the very next probe.");
        //#endif

        var healthUrl = new Uri(server.ApiAppAddress, BitFabricPaths.HealthV1.TrimStart('/'));

        using (var anonymousClient = server.CreateRawHttpClient())
        using (var anonymousResponse = await anonymousClient.GetAsync(healthUrl, TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode, "An anonymous caller reads the report.");
        }

        await using (var userClient = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(userClient, TestContext.CancellationToken);

            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userClient.HttpClient.GetAsync(healthUrl, TestContext.CancellationToken),
                "A signed-in user without the feature reads the report.");
        }

        await using var adminClient = server.CreateAppClient();
        await adminClient.AuthManager.SignIn(new() { Email = TestData.DefaultTestEmail, Password = TestData.DefaultTestPassword }, TestContext.CancellationToken);

        using HttpRequestMessage request = new(HttpMethod.Get, healthUrl);
        request.Options.Set(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), [HttpStatusCode.ServiceUnavailable]);

        using var response = await adminClient.HttpClient.SendAsync(request, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode, "An Unhealthy report answers 503, the way /health does.");
        Assert.IsNotNull(response.Headers.CacheControl, "The report, which carries each failure's exception, may be cached.");
        Assert.IsTrue(response.Headers.CacheControl.NoStore, "The report, which carries each failure's exception, is cached.");

        var report = await response.Content.ReadFromJsonAsync(adminClient.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<HealthReportDto>(), TestContext.CancellationToken);
        Assert.IsNotNull(report);

        var failing = report.Entries["failing"];
        Assert.AreEqual(HealthCheckStatus.Unhealthy, failing.Status);
        Assert.IsFalse(string.IsNullOrWhiteSpace(failing.Description), "The operator isn't told why the check failed.");
        Assert.Contains("The test broke it", failing.Exception ?? "", "The operator isn't told what the check ran into.");

        Assert.AreEqual(HealthCheckStatus.Healthy, report.Entries["signIn"].Status, "An optional service left unconfigured makes the app look unwell.");
        Assert.IsTrue(report.Entries["signIn"].IsNotConfigured);

        Assert.AreEqual(HealthCheckStatus.Degraded, report.Entries["paymentGateway"].Status, "A service that must be set up goes unnoticed when it isn't.");
        Assert.IsTrue(report.Entries["paymentGateway"].IsNotConfigured, "A missing setting reads like a failing service.");

        Assert.AreEqual(HealthCheckStatus.Degraded, report.Entries["translator"].Status, "A check that can't be created takes the whole report down.");
        Assert.Contains("Translator:Region", report.Entries["translator"].Exception ?? "", "The operator isn't told why the check can't run.");

        Assert.AreEqual(HealthCheckStatus.Degraded, report.Entries["maps"].Status);
        Assert.IsFalse(report.Entries["maps"].IsNotConfigured, "A slow service reads like a missing setting.");

        // Outside Development the template's own stand-ins for what a deployment left unconfigured: optional ones report
        // Healthy, so the public /health a monitor reads stays Healthy, while the ones whose absence breaks something a quick
        // try of the app doesn't show stay Degraded until they are set up. Only the services are built.
        string[] mustBeNoticed =
        [
            "smtp",
            "sms",
            //#if (cloudflare == true)
            "cloudflare",
            //#endif
            //#if (sentry == true)
            "sentry",
            //#endif
            //#if (appInsights == true)
            "appInsights",
            //#endif
        ];

        await using var productionServices = BuildProductionServicesWithNothingConfigured();

        var standIns = productionServices.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations
            .Where(registration => registration.Tags.Contains(HealthCheckTags.NotConfigured)).ToArray();

        foreach (var name in mustBeNoticed)
        {
            Assert.Contains(registration => registration.Name == name, standIns, $"Outside Development, an unconfigured '{name}' goes unreported.");
        }

        // The SMS still carries the code, so an unconfigured WhatsApp or Telegram is only noted, as Healthy (below).
        foreach (var name in new[] { "whatsapp", "telegram" })
        {
            Assert.Contains(registration => registration.Name == name, standIns, $"Outside Development, an unconfigured '{name}' isn't reported as not configured.");
        }

        foreach (var registration in standIns)
        {
            var result = await registration.Factory(productionServices).CheckHealthAsync(new HealthCheckContext { Registration = registration }, TestContext.CancellationToken);

            Assert.AreEqual(mustBeNoticed.Contains(registration.Name) ? HealthStatus.Degraded : HealthStatus.Healthy, result.Status, $"'{registration.Name}': {result.Description}");
            Assert.IsFalse(string.IsNullOrWhiteSpace(result.Description), $"'{registration.Name}' doesn't say which setting is missing.");
        }

        Assert.Contains(registration => mustBeNoticed.Contains(registration.Name) is false, standIns, "No optional service is left unconfigured, so the Healthy half proves nothing.");
    }

    private static ServiceProvider BuildProductionServicesWithNothingConfigured()
    {
        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        // The checks are Server.Api's, and so is the appsettings.json they are built with.
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ApplicationName = typeof(Server.Api.Program).Assembly.GetName().Name,
            ContentRootPath = AppTestServer.ProjectDirectoryOf(typeof(Server.Api.Program).Assembly.GetName().Name!)
        });

        builder.Configuration.AddSharedConfigurations();
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#else
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ApplicationName = typeof(Server.Web.Program).Assembly.GetName().Name
        });

        builder.Configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
        //#endif

        // Blank, whatever the machine's environment variables hold.
        foreach (var key in new[]
        {
            "ConnectionStrings:smtp", "Sms:Providers:Twilio:AccountSid", "Authentication:Keycloak:KeycloakUrl", "Authentication:AzureAD:ClientId",
            "Authentication:Google:ClientId", "Authentication:GitHub:ClientId", "Authentication:Twitter:ConsumerKey", "Authentication:Facebook:AppId",
            "Authentication:Apple:ClientId", "Cloudflare:ApiToken", "Azure:SignalR:ConnectionString", "AdsPushFirebase:PrivateKey",
            "AdsPushAPNS:P8PrivateKey", "AI:OpenAI:ChatApiKey", "AI:OpenAI:EmbeddingApiKey", "AI:HuggingFace:EmbeddingEndpoint",
            "AI:OpenAI:SpeechToTextApiKey", "AI:OpenAI:TextToSpeechApiKey", "AI:OpenAI:RealtimeApiKey", "Sentry:Dsn",
            "AdsPushVapid:PrivateKey", "ApplicationInsights:ConnectionString", "OTEL_EXPORTER_OTLP_ENDPOINT",
            "OTEL_EXPORTER_OTLP_LOGS_ENDPOINT", "Belemetry:OtlpEndpoint", "AspireDashboard:Url", "WhatsApp:AccessToken", "Telegram:AccessToken"
        })
        {
            builder.Configuration[key] = "";
        }

        //#if (api == "Standalone")
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        builder.Services.AddSharedProjectServices(builder.Configuration);
        Server.Api.Program.AddServerApiProjectServices(builder);
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#else
        builder.AddServerWebProjectServices();
        //#endif

        return builder.Services.BuildServiceProvider();
    }
    //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")

    private sealed class ScriptedChatClient : IChatClient
    {
        public int Calls { get; private set; }

        public Exception? Failure { get; set; }

        public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            Calls++;

            return Failure is null
                ? Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "OK")))
                : Task.FromException<ChatResponse>(Failure);
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() { }
    }
    //#endif
}
