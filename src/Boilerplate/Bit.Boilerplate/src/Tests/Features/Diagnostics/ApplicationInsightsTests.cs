using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Bit.Belemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace Boilerplate.Tests.Features.Diagnostics;

/// <summary>
/// The CD writes APPLICATION_INSIGHTS_CONNECTION_STRING into every app it builds, and each app takes its environment as
/// the namespace of its cloud role, the only thing Application Insights tells apps apart by, so environments can share a
/// resource (See the Logging, OpenTelemetry and health checks board, /boards/logging-telemetry-health in the Workbench).
/// </summary>
[TestClass]
public class ApplicationInsightsTests
{
    private const string InstrumentationKey = "8a1f9d4c-2b3e-4f5a-9c8d-7e6f5a4b3c2d";

    public TestContext TestContext { get; set; } = default!;

    [TestMethod, TestCategory("UnitTest")]
    public void AnApp_Should_SendToApplicationInsights_UnderItsEnvironment_OnlyWithAConnectionString()
    {
        var connectionString = $"InstrumentationKey={InstrumentationKey};IngestionEndpoint=https://westeurope-5.in.applicationinsights.azure.com/";

        var options = new BelemetryOptions().ConfigureAppTelemetry(Configuration(connectionString));

        Assert.AreEqual(connectionString, options.AzureMonitorExporters.Single().ConnectionString);
        Assert.AreEqual(AppEnvironment.Current, options.ServiceNamespace, "The cloud role reads [Production]/serverapi or [Test]/serverapi.");
        Assert.AreEqual(AppEnvironment.Current, options.Environment);

        var withoutIt = new BelemetryOptions().ConfigureAppTelemetry(Configuration(null));

        Assert.IsEmpty(withoutIt.AzureMonitorExporters);
        Assert.IsNull(withoutIt.ServiceNamespace, "Without Application Insights, the OTLP backends keep the service name alone.");
        Assert.AreEqual(AppEnvironment.Current, withoutIt.Environment);
    }

    /// <summary>
    /// The servers post their requests, dependencies and logs to the ingestion endpoint of the connection string, each
    /// envelope tagged with the environment's cloud role. A stand-in of the endpoint takes them.
    /// </summary>
    [TestMethod, TestCategory("IntegrationTest")]
    public async Task TheServer_Should_SendItsTelemetry_TaggedWithTheEnvironment()
    {
        var envelopes = new ConcurrentQueue<JsonNode>();

        var ingestionBuilder = WebApplication.CreateSlimBuilder();
        ingestionBuilder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var ingestion = ingestionBuilder.Build();
        ingestion.MapPost("/v2.1/track", async (HttpRequest request) =>
        {
            var body = await new StreamReader(request.Body).ReadToEndAsync();
            foreach (var envelope in Envelopes(body))
            {
                envelopes.Enqueue(envelope);
            }
            return Results.Ok(new { itemsReceived = 1, itemsAccepted = 1, errors = Array.Empty<object>() });
        });
        await ingestion.StartAsync(TestContext.CancellationToken);

        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.FakeExternalStatistics(),
            configureTestConfiguration: configuration =>
            {
                configuration["ApplicationInsights:ConnectionString"] = $"InstrumentationKey={InstrumentationKey};IngestionEndpoint={ingestion.Urls.Single()}/";
            })
            .Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };
        using var stopWaiting = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        stopWaiting.CancelAfter(TimeSpan.FromMinutes(1));

        JsonNode? request = null;
        while (request is null)
        {
            (await visitor.GetAsync("/", stopWaiting.Token)).EnsureSuccessStatusCode();
            await Task.Delay(TimeSpan.FromSeconds(1), stopWaiting.Token);
            request = envelopes.FirstOrDefault(envelope => envelope["data"]?["baseType"]?.ToString() is "RequestData");
        }

        var role = (string?)request["tags"]!["ai.cloud.role"];
        Assert.IsNotNull(role, "Every envelope names its cloud role.");
        Assert.AreEqual(InstrumentationKey, (string?)request["iKey"]);
        Assert.StartsWith($"[{AppEnvironment.Current}]/", role, "The environment tells Test's telemetry from Production's in a shared resource.");
    }

    private static IConfiguration Configuration(string? connectionString) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["ApplicationInsights:ConnectionString"] = connectionString })
        .Build();

    /// <summary>The ingestion endpoint takes a JSON array of envelopes, or one envelope a line.</summary>
    private static IEnumerable<JsonNode> Envelopes(string body)
    {
        if (body.TrimStart().StartsWith('['))
            return JsonNode.Parse(body)!.AsArray().OfType<JsonNode>();

        return body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line => JsonNode.Parse(line)!);
    }
}
