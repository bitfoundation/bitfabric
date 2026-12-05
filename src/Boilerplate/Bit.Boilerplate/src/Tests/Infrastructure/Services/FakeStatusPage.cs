using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Boilerplate.Client.Core;

namespace Boilerplate.Tests.Infrastructure.Services;

/// <summary>
/// A status page for the app to read (See <c>ClientCoreSettings.StatusPageSummaryUrl</c>), served by the test server
/// itself, so Blazor Server, which reads it on the server, and WebAssembly, which reads it from the browser on the app's
/// own origin, both reach it. It answers with all clear until the test says otherwise.
/// <code>
/// await using var server = new AppTestServer(Context);
/// var statusPage = new FakeStatusPage(server);
/// statusPage.AnswerWithIncident();
/// await server.Build(configureTestConfiguration: statusPage.PointAppAtIt, configureTestEndpoints: statusPage.Map).Start(...);
/// </code>
/// </summary>
public sealed class FakeStatusPage
{
    public const string SummaryPath = "/test-status-page/summary.json";

    public const string IncidentName = "Sign-in stopped working";

    public const string IncidentUpdate = "We found the cause and are rolling out a fix.";

    private readonly AppTestServer server;

    private volatile Answer answer = new(HttpStatusCode.OK, AllClearSummary());

    private int requestCount;

    public FakeStatusPage(AppTestServer server)
    {
        this.server = server;
        server.BrowserAppConfiguration[nameof(ClientCoreSettings.StatusPageSummaryUrl)] = SummaryUrl.ToString();
    }

    public Uri SummaryUrl => new(server.WebAppAddress, SummaryPath);

    /// <summary>How many times the summary was asked for.</summary>
    public int RequestCount => Volatile.Read(ref requestCount);

    /// <summary>An unresolved, major incident named <see cref="IncidentName"/>, its latest update <see cref="IncidentUpdate"/>.</summary>
    public void AnswerWithIncident() => answer = new(HttpStatusCode.OK, IncidentSummary(DateTimeOffset.UtcNow));

    /// <summary>No incident and no maintenance.</summary>
    public void AnswerAllClear() => answer = new(HttpStatusCode.OK, AllClearSummary());

    /// <summary>A 500, as a status page that is itself down answers.</summary>
    public void AnswerWithServerError() => answer = new(HttpStatusCode.InternalServerError, "Internal Server Error");

    /// <summary>Points the app's server at the summary; the constructor already pointed the browser's WebAssembly app at it.</summary>
    public void PointAppAtIt(ConfigurationManager configuration)
    {
        configuration[nameof(ClientCoreSettings.StatusPageSummaryUrl)] = SummaryUrl.ToString();
    }

    public void Map(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(SummaryPath, (HttpContext context) =>
        {
            Interlocked.Increment(ref requestCount);

            var current = answer;

            context.Response.Headers.CacheControl = "no-store";

            return Results.Content(current.Body, current.StatusCode is HttpStatusCode.OK ? "application/json" : "text/plain", statusCode: (int)current.StatusCode);
        }).AllowAnonymous();
    }

    /// <summary>Waits until the summary was asked for <paramref name="count"/> times in all, or throws after a timeout.</summary>
    public async Task WaitForRequests(int count, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (RequestCount < count)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                throw new TimeoutException($"The app asked the status page at {SummaryUrl} {RequestCount} of {count} times within 30 seconds.");

            await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken);
        }
    }

    private sealed record Answer(HttpStatusCode StatusCode, string Body);

    // bit Fabric's api/v1/PublicStatus/Summary/{page}, which is Atlassian Statuspage's summary.json in shape.
    private static string IncidentSummary(DateTimeOffset now) => $$"""
        {
          "page": { "id": "test", "name": "Test status page", "url": "https://status.example.com", "updated_at": "{{now:O}}" },
          "components": [ { "id": "sign-in", "name": "Sign-in", "status": "major_outage" } ],
          "incidents": [
            {
              "id": "test-incident", "name": "{{IncidentName}}", "status": "identified", "impact": "major", "created_at": "{{now.AddMinutes(-10):O}}",
              "shortlink": "https://status.example.com/incidents/test-incident",
              "incident_updates": [
                { "status": "identified", "body": "{{IncidentUpdate}}", "created_at": "{{now.AddMinutes(-2):O}}" },
                { "status": "investigating", "body": "Looking into it.", "created_at": "{{now.AddMinutes(-10):O}}" }
              ]
            }
          ],
          "scheduled_maintenances": [],
          "status": { "indicator": "major", "description": "{{IncidentName}}" }
        }
        """;

    private static string AllClearSummary() => """
        {
          "page": { "id": "test", "name": "Test status page", "url": "https://status.example.com" },
          "components": [ { "id": "sign-in", "name": "Sign-in", "status": "operational" } ],
          "incidents": [],
          "scheduled_maintenances": [],
          "status": { "indicator": "none", "description": "All Systems Operational" }
        }
        """;
}
