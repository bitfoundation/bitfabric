//+:cnd:noEmit
using Bit.Belemetry;
using Microsoft.Extensions.Configuration;
//#if (appInsights == true)
using System.Collections.Concurrent;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
//#endif

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class TelemetryReachesItsDestinationTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A deployment's servers send their telemetry over gRPC to an address inside the Docker Compose network, which a page
    /// can neither reach nor speak, so the page posts what only it sees - its errors, page views and web vitals - to
    /// <c>Belemetry:OtlpEndpoint</c>, which its Content-Security-Policy has to allow, or the browser drops it silently.
    /// With Application Insights, the servers post there too, each envelope tagged with the environment.
    /// </summary>
    [TestMethod]
    public async Task TelemetryReachesItsDestination()
    {
        //#if (appInsights == true)
        const string instrumentationKey = "8a1f9d4c-2b3e-4f5a-9c8d-7e6f5a4b3c2d";

        var envelopes = new ConcurrentQueue<JsonNode>();

        var ingestionBuilder = WebApplication.CreateSlimBuilder();
        ingestionBuilder.WebHost.UseUrls("http://127.0.0.1:0");
        await using var ingestion = ingestionBuilder.Build();
        ingestion.MapPost("/v2.1/track", async (HttpRequest request) =>
        {
            foreach (var envelope in Envelopes(await new StreamReader(request.Body).ReadToEndAsync()))
            {
                envelopes.Enqueue(envelope);
            }
            return Results.Ok(new { itemsReceived = 1, itemsAccepted = 1, errors = Array.Empty<object>() });
        });
        await ingestion.StartAsync(TestContext.CancellationToken);

        //#endif
        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.FakeExternalStatistics(),
            configureTestConfiguration: configuration =>
            {
                configuration["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://compose-dashboard:18889";
                configuration["OTEL_EXPORTER_OTLP_PROTOCOL"] = "grpc";
                configuration["Belemetry:OtlpEndpoint"] = "https://app.example.invalid";
                //#if (appInsights == true)
                configuration["ApplicationInsights:ConnectionString"] = $"InstrumentationKey={instrumentationKey};IngestionEndpoint={ingestion.Urls.Single()}/";
                //#endif
            })
            .Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };

        var html = await visitor.GetStringAsync("/", TestContext.CancellationToken);

        Assert.Contains("app.example.invalid", html, "The page has nowhere to send what only it sees.");
        Assert.DoesNotContain("compose-dashboard", html, "Every page is told the servers' own, internal endpoint.");
        //#if (appInsights == true)
        Assert.Contains(instrumentationKey, html, "The page sends nothing to Application Insights.");

        using var stopWaiting = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        stopWaiting.CancelAfter(TimeSpan.FromMinutes(1));

        JsonNode? request = null;
        while (request is null)
        {
            (await visitor.GetAsync("/", stopWaiting.Token)).EnsureSuccessStatusCode();
            await Task.Delay(TimeSpan.FromSeconds(1), stopWaiting.Token);
            request = envelopes.FirstOrDefault(envelope => envelope["data"]?["baseType"]?.ToString() is "RequestData");
        }

        Assert.AreEqual(instrumentationKey, (string?)request["iKey"]);
        Assert.StartsWith($"[{AppEnvironment.Current}]/", (string?)request["tags"]?["ai.cloud.role"] ?? "", "Test's telemetry can't be told from Production's in a shared resource.");
        //#endif

        // The address the page posts to is the one its Content-Security-Policy allows; one carrying a password is never put
        // into a public page, and the page posts to the servers' own OTLP/HTTP endpoint instead.
        foreach (var (browserEndpoint, pagePostsTo) in new[] { ("https://app.example.invalid", "https://app.example.invalid"), ("https://user:password@app.example.invalid", "https://collector.example.invalid") })
        {
            var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "https://collector.example.invalid",
                ["OTEL_EXPORTER_OTLP_PROTOCOL"] = "http/protobuf",
                ["Belemetry:OtlpEndpoint"] = browserEndpoint
            }).Build();

            var otlp = new BelemetryOptions().ConfigureAppTelemetry(configuration).OtlpExporters.Single();
            var connectSrc = ConnectSrc(configuration);

            Assert.AreEqual(pagePostsTo, (otlp.BrowserEndpoint ?? otlp.Endpoint)!.GetLeftPart(UriPartial.Authority), $"With {browserEndpoint}, the page posts somewhere else.");
            Assert.IsTrue(Allows(connectSrc, new Uri(pagePostsTo)), $"The page's policy blocks its own telemetry to {pagePostsTo}: {connectSrc}");

            if (pagePostsTo != browserEndpoint)
            {
                Assert.DoesNotContain("app.example.invalid", connectSrc, "An endpoint carrying a password reaches the page's policy.");
            }
        }
        //#if (appInsights == true)

        var appInsightsConfiguration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ApplicationInsights:ConnectionString"] = $"InstrumentationKey={instrumentationKey};IngestionEndpoint=https://westeurope-5.in.applicationinsights.azure.com/",
            ["ApplicationInsights:MetricsExportInterval"] = "00:05:00"
        }).Build();

        Assert.IsTrue(Allows(ConnectSrc(appInsightsConfiguration), new Uri("https://westeurope-5.in.applicationinsights.azure.com/")),
            "The page's policy blocks its telemetry to Application Insights.");

        var appInsights = new BelemetryOptions().ConfigureAppTelemetry(appInsightsConfiguration).AzureMonitorExporters.Single();
        Assert.AreEqual(TimeSpan.FromMinutes(5), appInsights.MetricsExportInterval, "The ApplicationInsights section doesn't reach the exporter.");
        //#endif
    }

    private static string ConnectSrc(IConfiguration configuration)
    {
        var csp = Boilerplate.Client.Core.Components.Layout.ContentSecurityPolicy.BuildCspString(new(),
            new AbsoluteServerAddressProvider { GetAddress = () => new Uri("https://api.example.invalid/") }, configuration);

        return csp.Split(';').Single(directive => directive.Trim().StartsWith("connect-src ", StringComparison.Ordinal)).Trim();
    }

    /// <summary>Whether a source of <paramref name="connectSrc"/>, a host wildcard included, lets the page reach <paramref name="address"/>.</summary>
    private static bool Allows(string connectSrc, Uri address)
    {
        return connectSrc.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Any(source =>
        {
            var separator = source.IndexOf("://", StringComparison.Ordinal);
            if (separator < 0 || source[..separator] != address.Scheme)
                return false;

            var host = source[(separator + 3)..].TrimEnd('/');

            return host.StartsWith("*.", StringComparison.Ordinal)
                ? address.Host.EndsWith(host[1..], StringComparison.OrdinalIgnoreCase)
                : string.Equals(host, address.Authority, StringComparison.OrdinalIgnoreCase);
        });
    }
    //#if (appInsights == true)

    /// <summary>The ingestion endpoint takes a JSON array of envelopes, or one envelope a line.</summary>
    private static IEnumerable<JsonNode> Envelopes(string body)
    {
        if (body.TrimStart().StartsWith('['))
            return JsonNode.Parse(body)!.AsArray().OfType<JsonNode>();

        return body.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(line => JsonNode.Parse(line)!);
    }
    //#endif
}
