//+:cnd:noEmit
using System.Reflection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Server.Shared.Infrastructure.Services;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class BitFabricReadsTheAppTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// What bit Fabric and a customer's monitor read from the app: <c>.well-known/bit-app/v1.json</c> to find its server, the
    /// settings to learn what is on and off, and the detailed report to tell a deployment from a restart and group each check.
    /// They code against these JSON names, so the names are pinned here on purpose.
    /// </summary>
    [TestMethod]
    public async Task BitFabricReadsTheApp()
    {
        const string cloudflareToken = "cloudflare-token-that-must-not-leave-the-app";
        const string cloudflareZone = "cloudflare-zone-that-must-not-leave-the-app";

        await using var server = new AppTestServer();

        await server.Build(
            configureTestApiAppServices: services =>
            {
                // The report runs every check, and none of them is under test here: nothing leaves the process.
                services.ConfigureHttpClientDefaults(httpClient => httpClient.ConfigurePrimaryHttpMessageHandler(() => new UnreachableHandler()));

                services.AddHealthChecks()
                    .AddCheck("paymentGateway", () => HealthCheckResult.Healthy(), tags: [HealthCheckCategories.Integrations])
                    .Describe("paymentGateway", "Payment gateway", "Money", "Authorizes and voids a one cent payment.");
            },
            configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:BlazorMode"] = "BlazorWebAssembly";
                configuration["WebAppRender:PrerenderEnabled"] = "true";
                configuration["ResponseCaching:EnableOutputCaching"] = "true";
                configuration["ResponseCaching:EnableCdnEdgeCaching"] = "false";
                //#if (signalR == true)
                configuration["HealthChecks:AppHubAddress"] = server.ApiAppAddress.ToString();
                //#endif
                configuration["Cloudflare:ApiToken"] = cloudflareToken;
                configuration["Cloudflare:ZoneIds:0"] = cloudflareZone;
                configuration["AppStores:AppStoreId"] = "6450611349";
                configuration["AppStores:GooglePlayId"] = "com.example.app";
                configuration["SupportedAppVersions:MinimumSupportedAndroidAppVersion"] = "2.1.0";
            }).Start(TestContext.CancellationToken);

        using var anonymous = new HttpClient();

        // Given only the app's address, bit Fabric finds its server here.
        var bitAppBody = await anonymous.GetStringAsync(new Uri(server.WebAppAddress, ".well-known/bit-app/v1.json"), TestContext.CancellationToken);
        using (var bitApp = JsonDocument.Parse(bitAppBody))
        {
            Assert.AreEqual("server", bitApp.RootElement.GetProperty("front_end").GetString(), bitAppBody);
            Assert.IsTrue(Uri.TryCreate(bitApp.RootElement.GetProperty("server").GetString(), UriKind.Absolute, out var serverAddress), bitAppBody);
            Assert.AreEqual("/manifest.json", bitApp.RootElement.GetProperty("manifest").GetString(), bitAppBody);

            using var metadata = await anonymous.GetAsync(new Uri(serverAddress, ".well-known/oauth-protected-resource/bitfabric"), TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, metadata.StatusCode, $"The server it names isn't the one whose /bitfabric bit Fabric reads: {serverAddress}");
        }

        var settingsUrl = new Uri(server.ApiAppAddress, BitFabricPaths.SettingsV1.TrimStart('/'));

        using (var anonymousResponse = await anonymous.GetAsync(settingsUrl, TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode, "Anyone reads the deployment's settings.");
        }

        await using var adminClient = server.CreateAppClient();
        await adminClient.AuthManager.SignIn(new() { Email = TestData.DefaultTestEmail, Password = TestData.DefaultTestPassword }, TestContext.CancellationToken);

        using var settingsResponse = await adminClient.HttpClient.GetAsync(settingsUrl, TestContext.CancellationToken);
        var settingsBody = await settingsResponse.Content.ReadAsStringAsync(TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.OK, settingsResponse.StatusCode, settingsBody);
        Assert.DoesNotContain(cloudflareToken, settingsBody, "A credential leaves the app with its settings.");
        Assert.DoesNotContain(cloudflareZone, settingsBody, "A credential leaves the app with its settings.");

        using (var json = JsonDocument.Parse(settingsBody))
        {
            var settings = json.RootElement;

            var template = settings.GetProperty("template");
            Assert.IsFalse(string.IsNullOrEmpty(template.GetProperty("version").GetString()), settingsBody);
            Assert.AreEqual(JsonValueKind.Object, template.GetProperty("options").ValueKind, settingsBody);

            var deployment = settings.GetProperty("deployment");
            Assert.IsFalse(string.IsNullOrEmpty(deployment.GetProperty("dotnetVersion").GetString()), settingsBody);
            Assert.IsFalse(string.IsNullOrEmpty(deployment.GetProperty("applicationVersion").GetString()), settingsBody);
            Assert.IsTrue(deployment.TryGetProperty("commit", out _), settingsBody);
            Assert.IsTrue(deployment.TryGetProperty("startedAt", out _), settingsBody);

            var rendering = settings.GetProperty("rendering");
            Assert.AreEqual("BlazorWebAssembly", rendering.GetProperty("blazorMode").GetString(), settingsBody);
            Assert.IsTrue(rendering.GetProperty("prerenderEnabled").GetBoolean(), settingsBody);

            // The list the service worker really reads, which is why the address is worth reporting.
            var serviceWorkerAssets = await anonymous.GetStringAsync(new Uri(server.WebAppAddress, rendering.GetProperty("serviceWorkerAssetsUrl").GetString()), TestContext.CancellationToken);
            Assert.Contains("self.assetsManifest", serviceWorkerAssets);

            var caching = settings.GetProperty("caching");
            Assert.IsTrue(caching.GetProperty("outputCachingEnabled").GetBoolean(), settingsBody);
            Assert.IsFalse(caching.GetProperty("cdnEdgeCachingEnabled").GetBoolean(), settingsBody);
            Assert.IsTrue(caching.GetProperty("cloudflareCachePurgeConfigured").GetBoolean(), "A credential is reported as whether it is set.");

            var security = settings.GetProperty("security");
            Assert.AreEqual(JsonValueKind.String, security.GetProperty("strictTransportSecurity").ValueKind, settingsBody);
            Assert.AreEqual(JsonValueKind.String, security.GetProperty("contentSecurityPolicy").ValueKind, settingsBody);
            Assert.AreEqual(JsonValueKind.Array, security.GetProperty("rateLimitPolicies").ValueKind, settingsBody);
            Assert.AreEqual(JsonValueKind.False, security.GetProperty("twoFactorRequired").ValueKind, settingsBody);
            Assert.IsTrue(security.GetProperty("passkeysEnabled").ValueKind is JsonValueKind.True or JsonValueKind.False, settingsBody);
            Assert.IsTrue(security.GetProperty("signUpOpen").ValueKind is JsonValueKind.True or JsonValueKind.False, settingsBody);

            Assert.AreSequenceEqual(CultureInfoManager.InvariantGlobalization ? [] : CultureInfoManager.SupportedCultures.Select(culture => culture.Culture.Name).ToArray(),
                settings.GetProperty("languages").GetProperty("supported").EnumerateArray().Select(culture => culture.GetString()!).ToArray(), settingsBody);

            var apps = settings.GetProperty("apps");
            Assert.AreEqual("6450611349", apps.GetProperty("appStoreId").GetString(), settingsBody);
            Assert.AreEqual("com.example.app", apps.GetProperty("googlePlayId").GetString(), settingsBody);
            Assert.AreEqual(JsonValueKind.Null, apps.GetProperty("microsoftStoreId").ValueKind, settingsBody);
            Assert.AreEqual("2.1.0", apps.GetProperty("minimumAndroidVersion").GetString(), settingsBody);

            Assert.IsTrue(settings.GetProperty("telemetry").GetProperty("samplingRatio").GetDouble() is > 0 and <= 1, settingsBody);
        }

        using HttpRequestMessage reportRequest = new(HttpMethod.Get, new Uri(server.ApiAppAddress, BitFabricPaths.HealthV1.TrimStart('/')));
        reportRequest.Options.Set(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), [HttpStatusCode.ServiceUnavailable]);

        using var reportResponse = await adminClient.HttpClient.SendAsync(reportRequest, TestContext.CancellationToken);
        var reportBody = await reportResponse.Content.ReadAsStringAsync(TestContext.CancellationToken);

        // A monitor marks a deployment where applicationVersion changes, and a restart where it stays and startedAt moves.
        using (var json = JsonDocument.Parse(reportBody))
        {
            var root = json.RootElement;

            var informationalVersion = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            Assert.AreEqual(informationalVersion, root.GetProperty("applicationVersion").GetString(), "The report doesn't name the build that answered.");
            Assert.AreEqual(Environment.MachineName, root.GetProperty("instanceName").GetString());
            Assert.IsTrue(root.TryGetProperty("startedAt", out _), reportBody);
            Assert.AreEqual("Integrations", root.GetProperty("entries").GetProperty("paymentGateway").GetProperty("category").GetString(), reportBody);
        }

        var report = JsonSerializer.Deserialize(reportBody, adminClient.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<HealthReportDto>());
        Assert.IsNotNull(report);

        using (var process = System.Diagnostics.Process.GetCurrentProcess())
        {
            Assert.IsLessThan(TimeSpan.FromSeconds(1), (report.StartedAt - new DateTimeOffset(process.StartTime.ToUniversalTime())).Duration(),
                $"startedAt isn't when the answering process started, so a monitor takes each report for a restart: {report.StartedAt:O}.");
        }

        // A monitor groups and shows a check it doesn't know by name, one of the app's own included.
        foreach (var (name, entry) in report.Entries)
        {
            Assert.IsFalse(string.IsNullOrEmpty(entry.Category), $"The '{name}' check has no category. Tag it with one of HealthCheckCategories.");
            Assert.AreNotEqual(name, entry.Title, $"The '{name}' check has no title. Describe it in HealthCheckDescriptions.");
            Assert.IsFalse(string.IsNullOrEmpty(entry.IconName), $"The '{name}' check has no icon.");
        }

        //#if (signalR == true)
        Assert.AreEqual(HealthCheckStatus.Healthy, report.Entries["appHub"].Status, $"The app's own hub is reported as down: {report.Entries["appHub"].Description}");
        //#endif

        var paymentGateway = report.Entries["paymentGateway"];
        Assert.AreEqual("Payment gateway", paymentGateway.Title, "A check of the app's own isn't described as it was registered.");
        Assert.AreEqual("Money", paymentGateway.IconName);
        Assert.AreEqual("Authorizes and voids a one cent payment.", paymentGateway.About);
    }

    private sealed class UnreachableHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException($"No route to {request.RequestUri?.Host}");
    }
}
