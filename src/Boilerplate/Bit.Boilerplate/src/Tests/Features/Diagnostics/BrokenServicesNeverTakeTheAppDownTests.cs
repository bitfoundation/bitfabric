//+:cnd:noEmit
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection.Extensions;
//#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
using Microsoft.Extensions.AI;
//#endif
//#if (signalR == true)
using System.Text.Json.Nodes;
using Boilerplate.Server.Api;
using Boilerplate.Server.Api.Features.Chatbot.VoiceCall;
//#endif

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class BrokenServicesNeverTakeTheAppDownTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The checks that are meant to take an instance out of rotation: the app can't serve without them.
    /// </summary>
    private static readonly string[] localChecks = ["binStorage", "AppDbContext", "hangfire", "appCertificate", "StackExchange.Redis_redis-persistent"];

    /// <summary>
    /// Every outside service the app can be given is set up here, and every one of them is down: each http call fails as an
    /// unreachable host does, the mail server's port is closed, and the AI providers fail. A load balancer and an orchestrator
    /// read /health and /alive, so neither may drain or restart an instance for it, and neither may tell a stranger more
    /// than one word.
    /// </summary>
    [TestMethod]
    public async Task BrokenServicesNeverTakeTheAppDown()
    {
        await using var server = new AppTestServer();

        await server.Build(
            configureTestApiAppServices: services =>
            {
                services.ConfigureHttpClientDefaults(httpClient => httpClient.ConfigurePrimaryHttpMessageHandler(() => new UnreachableHandler()));
                //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")

                var chatClient = A.Fake<IChatClient>();
                A.CallTo(() => chatClient.GetResponseAsync(A<IEnumerable<ChatMessage>>._, A<ChatOptions?>._, A<CancellationToken>._)).ThrowsAsync(new HttpRequestException("insufficient_quota"));
                services.Replace(ServiceDescriptor.Singleton(chatClient));

                var embeddingGenerator = A.Fake<IEmbeddingGenerator<string, Embedding<float>>>();
                A.CallTo(() => embeddingGenerator.GenerateAsync(A<IEnumerable<string>>._, A<EmbeddingGenerationOptions?>._, A<CancellationToken>._)).ThrowsAsync(new HttpRequestException("insufficient_quota"));
                services.Replace(ServiceDescriptor.Singleton(embeddingGenerator));
                //#endif
                //#if (signalR == true)

#pragma warning disable MEAI001 // ISpeechToTextClient and ITextToSpeechClient are still experimental.
                var speechToTextClient = A.Fake<ISpeechToTextClient>();
                A.CallTo(() => speechToTextClient.GetTextAsync(A<Stream>._, A<SpeechToTextOptions?>._, A<CancellationToken>._)).ThrowsAsync(new HttpRequestException("insufficient_quota"));
                services.Replace(ServiceDescriptor.Singleton(speechToTextClient));

                var textToSpeechClient = A.Fake<ITextToSpeechClient>();
                A.CallTo(() => textToSpeechClient.GetAudioAsync(A<string>._, A<TextToSpeechOptions?>._, A<CancellationToken>._)).ThrowsAsync(new HttpRequestException("insufficient_quota"));
                services.Replace(ServiceDescriptor.Singleton(textToSpeechClient));
#pragma warning restore MEAI001

                services.Replace(ServiceDescriptor.Singleton<OpenAIRealtimeCallClient>(new FailingRealtimeCallClient()));
                //#endif
            },
            configureTestConfiguration: configuration =>
            {
                // A real-looking mail server, as emailDelivery stays out where mail is caught, on a port nothing listens on.
                configuration["ConnectionStrings:smtp"] = $"Endpoint=smtp://127.0.0.1:{ClosedPort()}";
                configuration["HealthChecks:Websites"] = "https://site.invalid";
                configuration["KEYCLOAK_HTTP"] = "http://keycloak.invalid/";
                configuration["Authentication:Keycloak:KeycloakUrl"] = "http://keycloak.invalid/";
                configuration["Authentication:Keycloak:Realm"] = "dev";
                configuration["Authentication:AzureAD:TenantId"] = "00000000-0000-0000-0000-000000000000";
                configuration["Authentication:AzureAD:ClientId"] = "not-a-real-client";
                configuration["Authentication:Google:ClientId"] = "not-a-real-client";
                configuration["Authentication:Google:ClientSecret"] = "not-a-real-secret";
                configuration["Authentication:GitHub:ClientId"] = "not-a-real-client";
                configuration["Authentication:GitHub:ClientSecret"] = "not-a-real-secret";
                configuration["Authentication:Twitter:ConsumerKey"] = "not-a-real-key";
                configuration["Authentication:Twitter:ConsumerSecret"] = "not-a-real-secret";
                configuration["Authentication:Facebook:AppId"] = "not-a-real-app";
                configuration["Authentication:Facebook:AppSecret"] = "not-a-real-secret";
                configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://otlp.invalid:4318";
                configuration["AspireDashboard:Url"] = "http://dashboard.invalid:18888";
                configuration["Sms:Providers:Twilio:AccountSid"] = "not-a-real-sid";
                configuration["Sms:Providers:Twilio:AuthToken"] = "not-a-real-token";
                configuration["Sms:Providers:Twilio:From"] = "+15005550006";
                configuration["WhatsApp:PhoneNumberId"] = "100000000000001";
                configuration["WhatsApp:AccessToken"] = "not-a-real-token";
                configuration["WhatsApp:TemplateName"] = "verification_code";
                configuration["Telegram:AccessToken"] = "not-a-real-token";
                //#if (cloudflare == true)
                configuration["Cloudflare:ApiToken"] = "not-a-real-token";
                configuration["Cloudflare:ZoneIds:0"] = "not-a-real-zone";
                //#endif
                //#if (sentry == true)
                configuration["Sentry:Dsn"] = "https://not-a-real-key@sentry.invalid/1";
                //#endif
                //#if (notification == true)
                configuration["AdsPushFirebase:PrivateKey"] = "not-a-real-key";
                configuration["AdsPushAPNS:P8PrivateKey"] = "not-a-real-key";
                //#endif
                //#if (appInsights == true)
                configuration["ApplicationInsights:ConnectionString"] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://ingestion.invalid/";
                //#endif
                //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
                configuration["AI:OpenAI:ChatApiKey"] = "not-a-real-key";
                configuration["AI:OpenAI:EmbeddingApiKey"] = "not-a-real-key";
                //#endif
                //#if (signalR == true)
                configuration["ServerApiUrl"] = "https://api.invalid";
                configuration["AI:OpenAI:SpeechToTextApiKey"] = "not-a-real-key";
                configuration["AI:OpenAI:TextToSpeechApiKey"] = "not-a-real-key";
                configuration["AI:OpenAI:RealtimeApiKey"] = "not-a-real-key";
                //#endif
            }).Start(TestContext.CancellationToken);

        var registrations = server.ApiApp.Services.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;
        var outsideServices = registrations.Where(registration => localChecks.Contains(registration.Name) is false).ToArray();

        // Every check the app adds for an outside service, and every one a customer adds the same way, can neither hang /health
        // nor fail it, and stays out of the liveness probe.
        foreach (var registration in outsideServices)
        {
            Assert.AreNotEqual(Timeout.InfiniteTimeSpan, registration.Timeout, $"The '{registration.Name}' check has no timeout, so a hung socket hangs /health with it.");
            Assert.AreEqual(HealthStatus.Degraded, registration.FailureStatus, $"A failing '{registration.Name}' check makes /health answer 503 and drains the instance.");
            Assert.DoesNotContain("live", registration.Tags, $"The '{registration.Name}' check makes /alive depend on something remote, so an outage restarts every instance.");
        }

        Assert.Contains("live", registrations.Single(registration => registration.Name is "binStorage").Tags, "The liveness probe still checks the instance itself.");

        // The control: the checks of the broken services did run, and failed.
        var report = await server.ApiApp.Services.GetRequiredService<HealthCheckService>()
            .CheckHealthAsync(registration => localChecks.Contains(registration.Name) is false, TestContext.CancellationToken);

        foreach (var name in new[]
        {
            "smtp", "sms", "whatsapp", "telegram", "keycloakIdentity", "googleSignIn", "gitHubSignIn", "twitterSignIn", "facebookSignIn", "entraId", "otlp", "aspireDashboard", "website:https://site.invalid/",
            //#if (cloudflare == true)
            "cloudflare",
            //#endif
            //#if (sentry == true)
            "sentry",
            //#endif
            //#if (notification == true)
            "firebase", "apns",
            //#endif
            //#if (appInsights == true)
            "appInsights",
            //#endif
            //#if (signalR == true || database == "PostgreSQL" || database == "SqlServer")
            "aiChat",
            //#endif
            //#if (signalR == true)
            "appHub",
            "aiSpeechToText", "aiTextToSpeech", "aiRealtime",
            //#endif
        })
        {
            Assert.IsTrue(report.Entries.TryGetValue(name, out var entry), $"No '{name}' check ran.");
            Assert.AreEqual(HealthStatus.Degraded, entry.Status, $"'{name}' is down, yet it reports {entry.Status}: {entry.Description}");
        }

        //#if (database == "PostgreSQL" || database == "SqlServer")
        // While semantic search is off, nothing asks for an embedding, so no check does either.
        Assert.AreEqual(AppDbContext.IsEmbeddingEnabled, report.Entries.ContainsKey("aiEmbedding"));
        //#endif

        Assert.DoesNotContain(entry => entry.Value.Status is HealthStatus.Unhealthy, report.Entries,
            $"An outside service reports Unhealthy: {string.Join(", ", report.Entries.Where(entry => entry.Value.Status is HealthStatus.Unhealthy).Select(entry => entry.Key))}");

        // Hangfire's check is Unhealthy until its server has written its first heartbeat, and that is not what is under test.
        await WaitUntilHealthy(server, "hangfire");

        using var anonymousClient = new HttpClient();

        Uri[] hosts = server.WebAppAddress == server.ApiAppAddress ? [server.WebAppAddress] : [server.WebAppAddress, server.ApiAppAddress];

        foreach (var host in hosts)
        {
            var alive = await GetPublicStatus(anonymousClient, new Uri(host, "alive"), registrations);
            Assert.AreEqual(nameof(HealthStatus.Healthy), alive, $"{host}alive");

            var health = await GetPublicStatus(anonymousClient, new Uri(host, "health"), registrations);
            Assert.AreEqual(host == server.ApiAppAddress ? nameof(HealthStatus.Degraded) : nameof(HealthStatus.Healthy), health,
                $"{host}health, whose host {(host == server.ApiAppAddress ? "runs" : "doesn't run")} the checks of the broken services.");
        }
        //#if (redis == true)

        // A standalone Server.Web has no connection to the persistent Redis, which only Server.Api's Hangfire and lock use;
        // its check there kept that Server.Web's /health at 503 forever.
        var webOnlyBuilder = WebApplication.CreateBuilder();
        webOnlyBuilder.AddServerSharedServices();
        await using var webOnlyServices = webOnlyBuilder.Services.BuildServiceProvider();

        Assert.DoesNotContain(registration => registration.Name is "StackExchange.Redis_redis-persistent",
            webOnlyServices.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations);
        //#endif
    }

    /// <summary>
    /// Asserts <paramref name="url"/> answers 200 with one word in plain text, naming none of the checks, and returns that word.
    /// </summary>
    private async Task<string> GetPublicStatus(HttpClient httpClient, Uri url, IEnumerable<HealthCheckRegistration> registrations)
    {
        using var response = await httpClient.GetAsync(url, TestContext.CancellationToken);
        var body = (await response.Content.ReadAsStringAsync(TestContext.CancellationToken)).Trim();

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{url} answered {(int)response.StatusCode}: {body}");
        Assert.IsNotNull(response.Content.Headers.ContentType, $"{url} answered with no Content-Type.");
        Assert.AreEqual("text/plain", response.Content.Headers.ContentType.MediaType, url.ToString());

        foreach (var registration in registrations)
        {
            Assert.DoesNotContain(registration.Name, body, $"{url} tells anyone which checks the app runs: {body}");
        }

        return body;
    }

    private async Task WaitUntilHealthy(AppTestServer server, string checkName)
    {
        var healthCheckService = server.ApiApp.Services.GetRequiredService<HealthCheckService>();
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (true)
        {
            var entry = (await healthCheckService.CheckHealthAsync(registration => registration.Name == checkName, TestContext.CancellationToken)).Entries[checkName];

            if (entry.Status is HealthStatus.Healthy)
                return;

            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"'{checkName}' is still {entry.Status}: {entry.Description}");

            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.CancellationToken);
        }
    }

    private static int ClosedPort()
    {
        using var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    /// <summary>Every request fails the way one to an unreachable host does.</summary>
    private sealed class UnreachableHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException($"No route to {request.RequestUri?.Host}");
    }
    //#if (signalR == true)

    private sealed class FailingRealtimeCallClient() : OpenAIRealtimeCallClient(Microsoft.Extensions.Options.Options.Create(new ServerApiSettings()), null!)
    {
        public override Task CreateClientSecret(JsonObject session, CancellationToken cancellationToken)
            => Task.FromException(new HttpRequestException("insufficient_quota"));
    }
    //#endif
}
