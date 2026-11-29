using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Client.Core.Infrastructure.Services.HttpMessageHandlers;

namespace Bit.Fabric.Tests.Features.Diagnostics;

/// <summary>
/// <c>/healthz</c> is where bit Fabric's own health is read: its monitoring reads it with a token, as it reads any other
/// app's (bitfabric-internal/specs/monitoring.md), and a global admin reads it signed in.
/// </summary>
[TestClass, TestCategory("IntegrationTest")]
public partial class HealthReportTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task TheHealthReport_Should_ShowAGlobalAdminEveryCheck_AndNobodyElse()
    {
        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var healthzUrl = new Uri(server.ApiAppAddress, "healthz");

        using (var anonymousClient = server.CreateRawHttpClient())
        using (var anonymousResponse = await anonymousClient.GetAsync(healthzUrl, TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode, "An anonymous caller must not read the report.");
        }

        var email = await TestUsers.SignUp(server, TestContext.CancellationToken);

        await using (var userClient = server.CreateAppClient())
        {
            await userClient.AuthManager.SignIn(new() { Email = email, Password = TestUsers.Password }, TestContext.CancellationToken);

            await Assert.ThrowsExactlyAsync<ForbiddenException>(
                () => userClient.HttpClient.GetAsync(healthzUrl, TestContext.CancellationToken),
                "A signed-in user without the feature must not read the report.");
        }

        await using var adminClient = server.CreateAppClient();
        await adminClient.AuthManager.SignIn(new() { Email = TestData.DefaultTestEmail, Password = TestData.DefaultTestPassword }, TestContext.CancellationToken);

        using HttpRequestMessage request = new(HttpMethod.Get, healthzUrl);
        // A check that fails here makes the answer a 503, with the report in its body all the same.
        request.Options.Set(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), [HttpStatusCode.ServiceUnavailable]);
        using var response = await adminClient.HttpClient.SendAsync(request, TestContext.CancellationToken);

        var report = await response.Content.ReadFromJsonAsync(
            adminClient.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<HealthReportDto>(), TestContext.CancellationToken);

        Assert.IsNotNull(report);

        foreach (var check in new[] { "AppDbContext", "hangfire", "binStorage" })
        {
            Assert.IsTrue(report.Entries.ContainsKey(check), $"The report names '{check}'.");
        }
    }

    /// <summary>
    /// A dependency without its settings is marked as not configured in /healthz, and reports Healthy, so the public /health,
    /// which is all a monitor reads while it can't read /healthz, stays Healthy for an app that only leaves an optional one
    /// unconfigured. One whose missing settings must not go unnoticed, such as SMS, keeps /health Degraded
    /// (bitfabric-internal/specs/monitoring.md, Decisions, 2026-11-29). /health runs only the stand-in here, so its answer is
    /// the stand-in's alone.
    /// </summary>
    [TestMethod]
    [DataRow(false, HealthCheckStatus.Healthy, DisplayName = "An optional dependency, such as a sign-in provider")]
    [DataRow(true, HealthCheckStatus.Degraded, DisplayName = "One whose missing settings must not go unnoticed, such as SMS")]
    public async Task AMissingConfiguration_Should_BeMarked_AndKeepHealthHealthy_UnlessItMustBeNoticed(bool degraded, HealthCheckStatus expected)
    {
        await using var server = new AppTestServer();

        await server.Build(configureTestApiAppServices: services =>
        {
            services.AddHealthChecks().AddNotConfiguredCheck("signIn", HealthCheckCategories.Identity, "Authentication:Provider", degraded);
            services.PostConfigure<HealthCheckServiceOptions>(options =>
            {
                foreach (var registration in options.Registrations.Where(registration => registration.Name is not "signIn").ToArray())
                {
                    options.Registrations.Remove(registration);
                }
            });
        }).Start(TestContext.CancellationToken);

        using (var anonymousClient = server.CreateRawHttpClient())
        using (var health = await anonymousClient.GetAsync(new Uri(server.ApiAppAddress, "health"), TestContext.CancellationToken))
        {
            Assert.AreEqual(HttpStatusCode.OK, health.StatusCode, "A missing configuration never takes the instance out of rotation.");
            Assert.AreEqual($"{expected}", (await health.Content.ReadAsStringAsync(TestContext.CancellationToken)).Trim());
        }

        await using var adminClient = server.CreateAppClient();
        await adminClient.AuthManager.SignIn(new() { Email = TestData.DefaultTestEmail, Password = TestData.DefaultTestPassword }, TestContext.CancellationToken);

        var report = await adminClient.HttpClient.GetFromJsonAsync(new Uri(server.ApiAppAddress, "healthz"),
            adminClient.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<HealthReportDto>(), TestContext.CancellationToken);

        Assert.IsNotNull(report);
        Assert.AreEqual(expected, report.Status);

        var signIn = report.Entries["signIn"];
        Assert.AreEqual(expected, signIn.Status);
        Assert.IsTrue(signIn.IsNotConfigured, "Healthy or not, /healthz says it only misses its settings.");
        Assert.Contains("Authentication:Provider is not configured", signIn.Description!);
        Assert.AreEqual("Identity", signIn.Category);
    }

    /// <summary>
    /// Outside development, each of bit Fabric's own dependencies without its settings names them and is marked as not
    /// configured. Only SMS and Cloudflare report Degraded, as backups do where only Production has them: important flows
    /// rely on SMS, and nothing shows the other two aren't working until it costs (bitfabric-internal/specs/monitoring.md,
    /// Decisions, 2026-11-29). Only the services are built, which leaves <c>AppEnvironment</c>, shared by the parallel tests,
    /// untouched.
    /// </summary>
    [TestMethod]
    public async Task UnconfiguredDependencies_Should_ReportHealthy_ExceptTheOnesToNotice_OutsideDevelopment()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = Environments.Production,
            ApplicationName = typeof(Server.Api.Program).Assembly.GetName().Name,
            ContentRootPath = AppTestServer.ProjectDirectoryOf(typeof(Server.Api.Program).Assembly.GetName().Name!)
        });

        builder.Configuration.AddSharedConfigurations();

        // Blank, whatever the machine's environment variables and user secrets hold.
        foreach (var key in new[]
        {
            "Sms:Providers:Twilio:AccountSid", "Cloudflare:ApiToken", "Authentication:AzureAD:ClientId", "Authentication:Google:ClientId",
            "Authentication:GitHub:ClientId", "Authentication:Twitter:ConsumerKey", "Authentication:Facebook:AppId", "Authentication:Apple:ClientId",
            "AdsPushVapid:PrivateKey", "AdsPushFirebase:PrivateKey", "AdsPushAPNS:P8PrivateKey", "AI:Anthropic:ChatApiKey", "AI:OpenAI:ChatApiKey",
            "AI:OpenAI:EmbeddingApiKey", "AI:HuggingFace:EmbeddingEndpoint", "AI:OpenAI:SpeechToTextApiKey", "AI:OpenAI:TextToSpeechApiKey",
            "AI:OpenAI:RealtimeApiKey", "ConnectionStrings:backups"
        })
        {
            builder.Configuration[key] = "";
        }

        builder.Services.AddSharedProjectServices(builder.Configuration);
        Server.Api.Program.AddServerApiProjectServices(builder);

        await using var serviceProvider = builder.Services.BuildServiceProvider();
        var registrations = serviceProvider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations;

        string[] degradedWhenNotConfigured = ["sms", "cloudflare"];
        string[] healthyWhenNotConfigured =
        [
            "googleSignIn", "gitHubSignIn", "twitterSignIn", "facebookSignIn", "entraId", "appleSignIn", "webPush", "firebase", "apns",
            "aiChat", "aiEmbedding", "aiSpeechToText", "aiTextToSpeech", "aiRealtime"
        ];

        foreach (var name in degradedWhenNotConfigured.Concat(healthyWhenNotConfigured))
        {
            var registration = registrations.SingleOrDefault(r => r.Name == name);
            Assert.IsNotNull(registration, $"No '{name}' health check is registered outside development.");

            var result = await registration.Factory(serviceProvider).CheckHealthAsync(new HealthCheckContext { Registration = registration }, TestContext.CancellationToken);

            Assert.AreEqual(degradedWhenNotConfigured.Contains(name) ? HealthStatus.Degraded : HealthStatus.Healthy, result.Status, $"'{name}': {result.Description}");
            Assert.Contains("is not configured", result.Description!, $"'{name}' must say what is missing.");
            Assert.Contains(HealthCheckTags.NotConfigured, registration.Tags, $"/healthz must report '{name}' as not configured.");
        }
    }
}
