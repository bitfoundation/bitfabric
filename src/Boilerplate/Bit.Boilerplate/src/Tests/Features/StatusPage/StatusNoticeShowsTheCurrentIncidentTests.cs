using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Boilerplate.Client.Core;
using Boilerplate.Client.Core.Infrastructure.Services;

namespace Boilerplate.Tests.Features.StatusPage;

[TestClass]
public class StatusNoticeShowsTheCurrentIncidentTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 25, 21, 14, 0, TimeSpan.Zero);

    // bit Fabric's api/v1/PublicStatus/Summary/{page}: incidents with their updates newest first, maintenance with its times only.
    private const string BitFabricSummary = """
        {
          "page": { "id": "bit-salesmodule", "name": "bit SalesModule", "url": "https://bitfabric.co/status/bit-salesmodule", "time_zone": "Etc/UTC", "updated_at": "2026-11-25T21:13:03+00:00" },
          "components": [ { "id": "01a2", "name": "Sign-in", "description": null, "status": "major_outage" } ],
          "incidents": [
            {
              "id": "a1", "name": "Email stopped working", "status": "investigating", "impact": "minor", "created_at": "2026-11-25T20:00:00+00:00",
              "shortlink": "https://bitfabric.co/status/bit-salesmodule#a1",
              "incident_updates": [ { "status": "investigating", "body": "Looking into it.", "created_at": "2026-11-25T20:00:00+00:00" } ]
            },
            {
              "id": "b2", "name": "Sign-in stopped working", "status": "identified", "impact": "major", "created_at": "2026-11-25T21:00:00+00:00",
              "shortlink": "https://bitfabric.co/status/bit-salesmodule#b2",
              "incident_updates": [
                { "status": "identified", "body": "We found the cause and are rolling out a fix.", "created_at": "2026-11-25T21:11:00+00:00" },
                { "status": "investigating", "body": "Looking into it.", "created_at": "2026-11-25T21:00:00+00:00" }
              ]
            }
          ],
          "scheduled_maintenances": [ { "name": "Database upgrade", "scheduled_for": "2026-11-25T23:00:00+00:00", "scheduled_until": "2026-11-25T23:30:00+00:00" } ],
          "status": { "indicator": "major", "description": "Sign-in stopped working" }
        }
        """;

    // Atlassian Statuspage's /api/v2/summary.json.
    private const string StatuspageSummary = """
        {
          "page": { "id": "kctbh9vrtdwd", "name": "Example", "url": "https://status.example.com", "updated_at": "2026-11-25T21:10:00.000Z" },
          "components": [],
          "incidents": [
            {
              "id": "p31zjtct2jer", "name": "Elevated error rates", "status": "monitoring", "impact": "critical",
              "created_at": "2026-11-25T19:50:00.000Z", "started_at": "2026-11-25T19:45:00.000Z", "updated_at": "2026-11-25T21:05:00.000Z",
              "shortlink": "https://stspg.io/abc",
              "incident_updates": [
                { "id": "u1", "status": "investigating", "body": "We are investigating.", "created_at": "2026-11-25T19:50:00.000Z", "display_at": "2026-11-25T19:50:00.000Z" },
                { "id": "u2", "status": "monitoring", "body": "A fix is in place and we are monitoring.", "created_at": "2026-11-25T21:05:00.000Z", "display_at": "2026-11-25T21:05:00.000Z" }
              ]
            }
          ],
          "scheduled_maintenances": [],
          "status": { "indicator": "critical", "description": "Major System Outage" }
        }
        """;

    /// <summary>
    /// During an outage or maintenance, the notice shows the worst incident and its latest news - from bit Fabric's status
    /// page and from Atlassian Statuspage's documented <c>summary.json</c> - and maintenance only while it is near or under
    /// way; nothing when all is well. A notice the user closed stays closed until there is news. The app's access token
    /// never goes to the status page; a status page that can't be reached changes nothing and floods no log; a broken
    /// summary or a wrong setting shows nothing and is logged; with no status page set nothing is asked.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task StatusNoticeShowsTheCurrentIncident()
    {
        var outage = StatusNotice.From(Parse(BitFabricSummary), Now)!;

        Assert.AreEqual(StatusNoticeKind.Outage, outage.Kind, "A major incident doesn't outrank a minor one and the maintenance.");
        Assert.AreEqual("Sign-in stopped working", outage.Title, "The notice shows another incident than the worst.");
        Assert.AreEqual("We found the cause and are rolling out a fix.", outage.Text, "The notice shows old news.");
        Assert.AreEqual(new DateTimeOffset(2026, 11, 25, 21, 0, 0, TimeSpan.Zero), outage.StartsAt);
        Assert.AreEqual("https://bitfabric.co/status/bit-salesmodule#b2", outage.Link);

        var statuspage = StatusNotice.From(Parse(StatuspageSummary), Now)!;

        Assert.AreEqual(StatusNoticeKind.Outage, statuspage.Kind);
        Assert.AreEqual("A fix is in place and we are monitoring.", statuspage.Text, "A Statuspage incident shows old news.");
        Assert.AreEqual(new DateTimeOffset(2026, 11, 25, 19, 45, 0, TimeSpan.Zero), statuspage.StartsAt, "A Statuspage incident shows when it was reported rather than when it started.");
        Assert.AreEqual("https://stspg.io/abc", statuspage.Link);

        StatusPageSummary Summary(StatusPageSummaryIncident maintenance) => new() { Page = new() { Url = "https://status.example.com" }, ScheduledMaintenances = [maintenance] };

        var soon = StatusNotice.From(Summary(new() { Name = "Database upgrade", ScheduledFor = Now.AddHours(2), ScheduledUntil = Now.AddHours(2.5) }), Now);
        Assert.IsNotNull(soon, "Users aren't warned of maintenance starting soon.");
        Assert.AreEqual(StatusNoticeKind.Maintenance, soon.Kind);
        Assert.IsFalse(soon.InProgress);

        Assert.IsTrue(StatusNotice.From(Summary(new() { Name = "Database upgrade", ScheduledFor = Now.AddMinutes(-10), ScheduledUntil = Now.AddMinutes(20) }), Now)!.InProgress, "Maintenance under way isn't shown as under way.");
        Assert.IsTrue(StatusNotice.From(Summary(new() { Name = "Overrunning", Status = "in_progress", ScheduledFor = Now.AddHours(-2), ScheduledUntil = Now.AddHours(-1) }), Now)!.InProgress,
            "Maintenance the service says is under way is shown as over because its planned end passed.");

        Assert.IsNull(StatusNotice.From(Summary(new() { Name = "Later", ScheduledFor = Now.AddDays(3), ScheduledUntil = Now.AddDays(3).AddHours(1) }), Now), "Users are warned of maintenance days away.");
        Assert.IsNull(StatusNotice.From(Summary(new() { Name = "Over", ScheduledFor = Now.AddHours(-3), ScheduledUntil = Now.AddHours(-2) }), Now), "Past maintenance is still shown.");
        Assert.IsNull(StatusNotice.From(Summary(new() { Name = "Done", Status = "completed", ScheduledFor = Now.AddMinutes(-10), ScheduledUntil = Now.AddMinutes(20) }), Now), "Completed maintenance is still shown.");

        Assert.IsNull(StatusNotice.From(Parse(AllClearSummary), Now), "A notice shows when all is well.");
        Assert.IsNull(StatusNotice.From(Parse(ResolvedSummary), Now), "A resolved incident is still shown.");
        Assert.IsNull(StatusNotice.From(Parse("{}"), Now), "A summary without its optional fields shows a notice.");

        var summary = Parse(BitFabricSummary);
        var key = StatusNotice.From(summary, Now)!.Key;
        Assert.AreEqual(key, StatusNotice.From(Parse(BitFabricSummary), Now.AddMinutes(3))!.Key, "A closed notice comes back with no news.");

        summary.Incidents![1].IncidentUpdates = [new() { Status = "monitoring", Body = "A fix is in place.", CreatedAt = Now }, .. summary.Incidents[1].IncidentUpdates!];
        Assert.AreNotEqual(key, StatusNotice.From(summary, Now)!.Key, "A closed notice stays closed when there is news.");

        HttpRequestMessage? sent = null;
        var service = new TestStatusPageService("https://api.example.com/summary.json", request =>
        {
            sent = request;
            return new(HttpStatusCode.OK) { Content = new StringContent(BitFabricSummary, System.Text.Encoding.UTF8, "application/json") };
        });

        Assert.IsNotNull(await service.GetNotice(TestContext.CancellationToken), "The status page's incident isn't shown.");
        Assert.IsNotNull(sent);
        Assert.IsNull(sent.Headers.Authorization, "The app's access token goes to the status page's host.");
        Assert.IsEmpty(service.Logger.Errors);

        var unreachable = new TestStatusPageService("https://api.example.com/summary.json", _ => throw new HttpRequestException("No such host is known."));
        Assert.IsNull(await unreachable.GetNotice(TestContext.CancellationToken));
        Assert.IsEmpty(unreachable.Logger.Errors, "An offline user floods the error log.");

        foreach (var answer in new Func<HttpRequestMessage, HttpResponseMessage>[]
        {
            _ => new(HttpStatusCode.BadGateway) { Content = new StringContent("<html>Bad gateway</html>") },
            _ => new(HttpStatusCode.OK) { Content = new StringContent("<html>Not a summary</html>", System.Text.Encoding.UTF8, "text/html") },
            _ => new(HttpStatusCode.OK) { Content = new StringContent(JunkSummary, System.Text.Encoding.UTF8, "application/json") }
        })
        {
            var broken = new TestStatusPageService("https://api.example.com/summary.json", answer);

            Assert.IsNull(await broken.GetNotice(TestContext.CancellationToken), "A broken summary is shown as a notice.");
            Assert.HasCount(1, broken.Logger.Errors, "A status page answering junk, a misconfigured address, goes unreported.");
        }

        string? current = BitFabricSummary;
        var during = new TestStatusPageService("https://api.example.com/summary.json", _ => current is null
            ? throw new HttpRequestException("No such host is known.")
            : new(HttpStatusCode.OK) { Content = new StringContent(current, System.Text.Encoding.UTF8, "application/json") });

        var shown = await during.GetNotice(TestContext.CancellationToken);
        Assert.IsNotNull(shown);

        current = null;
        Assert.AreEqual(shown, await during.GetNotice(TestContext.CancellationToken), "The notice goes away when the status page can't be reached for a moment.");

        current = AllClearSummary;
        Assert.IsNull(await during.GetNotice(TestContext.CancellationToken), "The notice stays once the incident is over.");

        var asked = false;

        var off = new TestStatusPageService(null, _ => { asked = true; return new(HttpStatusCode.OK); });
        Assert.IsFalse(off.IsEnabled);
        Assert.IsNull(await off.GetNotice(TestContext.CancellationToken));
        Assert.IsEmpty(off.Logger.Errors);

        var wrong = new TestStatusPageService("status/summary.json", _ => { asked = true; return new(HttpStatusCode.OK); });
        Assert.IsNull(await wrong.GetNotice(TestContext.CancellationToken));
        Assert.HasCount(1, wrong.Logger.Errors, "A status page setting that isn't an address goes unreported.");

        Assert.IsFalse(asked, "The app asks a status page it has no address for.");
    }

    private static StatusPageSummary Parse(string json) => JsonSerializer.Deserialize(json, StatusPageSummaryJsonContext.Default.StatusPageSummary)!;

    private const string AllClearSummary = """{ "page": { "url": "https://status.example.com" }, "incidents": [], "scheduled_maintenances": [], "status": { "indicator": "none" } }""";

    private const string ResolvedSummary = """{ "incidents": [ { "id": "x", "name": "Fixed", "status": "resolved", "impact": "major" } ] }""";

    private const string JunkSummary = """{ "incidents": "not a list" }""";

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    private sealed class TestStatusPageService(string? url, Func<HttpRequestMessage, HttpResponseMessage> answer, ErrorsLogger logger)
        : StatusPageService(new ClientCoreSettings { ServerAddress = "/", StatusPageSummaryUrl = url }, new FixedTimeProvider(Now), logger)
    {
        public TestStatusPageService(string? url, Func<HttpRequestMessage, HttpResponseMessage> answer)
            : this(url, answer, new ErrorsLogger())
        {
        }

        public ErrorsLogger Logger { get; } = logger;

        protected override HttpClient CreateHttpClient() => new(new AnswerHandler(answer));
    }

    private sealed class AnswerHandler(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer(request));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    public sealed class ErrorsLogger : ILogger<StatusPageService>
    {
        public List<string> Errors { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Error)
            {
                Errors.Add(formatter(state, exception));
            }
        }
    }
}
