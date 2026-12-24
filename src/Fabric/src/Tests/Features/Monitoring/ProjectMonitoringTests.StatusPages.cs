using System.Net;
using Bit.Fabric.Server.Api.Infrastructure.Data;
using Bit.Fabric.Server.Shared.Infrastructure.Services;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Tests.Features.Identity;
using Microsoft.AspNetCore.OutputCaching;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>Status pages (bitfabric-internal/specs/monitoring.md, Status page), from a fake customer app's rounds.</summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    public async Task AStatusPage_Should_StartWithTheAppsParts_AndShowNothingUntilPublished()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);

        Assert.StartsWith("customer-app", page.Slug!);
        Assert.IsFalse(page.IsPublished);
        // A component per kind of part, named as the app's users would; the part that only misses its settings is in none.
        Assert.AreSequenceEqual(new[] { "Website and app", "Email, SMS and notifications", "Connected services" }, page.Components.Select(component => component.Name["en-US"]).ToArray());
        Assert.DoesNotContain(component => component.CheckKeys.Contains("googleSignIn"), page.Components);

        await using var visitor = server.CreateAppClient();
        var publicStatus = visitor.GetController<IPublicStatusController>();
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => publicStatus.Get(page.Slug!, null, TestContext.CancellationToken), "Nobody sees a page before it's published.");

        page.IsPublished = true;
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);

        var shown = await publicStatus.Get(page.Slug!, "en-US", TestContext.CancellationToken);
        Assert.AreEqual("Customer app", shown.Name);
        Assert.AreEqual(ProjectHealth.Operational, shown.State);
        Assert.HasCount(3, shown.Components);
    }

    [TestMethod]
    public async Task AnIncident_Should_ShowOnThePartsItTouches_WithoutAWordOfTheReport()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);

        customerApp.Fail("smtp", "The mail server at mail.internal.example didn't answer.");
        await Probe(server, project.Id);
        await Probe(server, project.Id);

        using var http = server.CreateRawHttpClient();
        var body = await http.GetStringAsync($"api/v1/PublicStatus/Get/{page.Slug}?language=en-US", TestContext.CancellationToken);
        var shown = JsonSerializer.Deserialize(body, AppJsonContext.Default.PublicStatusDto)!;

        Assert.AreEqual(ProjectHealth.Degraded, shown.State);
        Assert.AreEqual(ProjectHealth.Degraded, shown.Components.Single(component => component.Name == "Email, SMS and notifications").State);
        Assert.AreEqual(ProjectHealth.Operational, shown.Components.Single(component => component.Name == "Website and app").State);
        Assert.AreEqual("Email not working properly", shown.Active.Single().Title);

        // The report stays with the team: no key, no description, nothing an attacker could read the app's insides from.
        Assert.DoesNotContain("smtp", body);
        Assert.DoesNotContain("mail.internal.example", body);
    }

    /// <summary>
    /// An incident keeps every part that ever joined it and the worst impact it reached, so a page that colored its
    /// components from the incident showed every component down for as long as one integration kept failing after the
    /// app had answered again.
    /// </summary>
    [TestMethod]
    public async Task AStatusPage_Should_ShowWhatFailsNow_RatherThanAllAnOpenIncidentEverHad()
    {
        var customerApp = new FakeCustomerApp();
        // Keeps no answer, so each read is the page as it is, not the minute's copy a round that changes no incident leaves.
        await using var server = await StartServer(customerApp, purges: new PurgedTags());
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);

        // An integration fails, the app stops answering for two rounds, as during a deployment, and answers again.
        customerApp.Fail("paymentGateway", "The gateway refused the test payment.");
        await Probe(server, project.Id);
        await Probe(server, project.Id);
        customerApp.Answers = false;
        await Probe(server, project.Id);
        await Probe(server, project.Id);
        customerApp.Answers = true;
        await Probe(server, project.Id);
        await Probe(server, project.Id);

        await using var visitor = server.CreateAppClient();
        var publicStatus = visitor.GetController<IPublicStatusController>();
        var shown = await publicStatus.Get(page.Slug!, "en-US", TestContext.CancellationToken);

        Assert.AreEqual(ProjectHealth.Down, shown.Active.Single().Impact, "The incident keeps the outage it reached.");
        Assert.AreEqual(ProjectHealth.Degraded, shown.State);
        Assert.AreEqual(ProjectHealth.Degraded, shown.Components.Single(component => component.Name == "Connected services").State);
        Assert.AreEqual(ProjectHealth.Operational, shown.Components.Single(component => component.Name == "Website and app").State);
        Assert.AreEqual(ProjectHealth.Operational, shown.Components.Single(component => component.Name == "Email, SMS and notifications").State);

        using var http = server.CreateRawHttpClient();
        var summary = await http.GetStringAsync($"api/v1/PublicStatus/Summary/{page.Slug}", TestContext.CancellationToken);
        Assert.Contains("\"indicator\":\"minor\"", summary);
        Assert.Contains("partial_outage", summary);
        Assert.DoesNotContain("major_outage", summary);
        Assert.Contains("degraded", await http.GetStringAsync($"api/v1/PublicStatus/Badge/{page.Slug}", TestContext.CancellationToken));

        // The report breaks and the public /health stands in, which names no part: the part stays as the last report read it.
        customerApp.HealthzFailsWith = HttpStatusCode.InternalServerError;
        await Probe(server, project.Id);
        await Probe(server, project.Id);

        shown = await publicStatus.Get(page.Slug!, "en-US", TestContext.CancellationToken);

        Assert.AreEqual(ProjectHealth.Degraded, shown.State);
        Assert.AreEqual(ProjectHealth.Degraded, shown.Components.Single(component => component.Name == "Connected services").State);
        Assert.AreEqual(ProjectHealth.Operational, shown.Components.Single(component => component.Name == "Website and app").State);
    }

    [TestMethod]
    public async Task TheTeam_Should_PostInEveryLanguageTheyWrite_AndAReaderGetsTheirs()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page.Languages = ["en-US", "fa-IR"];
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);

        await statusPages.Post(new()
        {
            MonitoringId = project.Id,
            Kind = ProjectIncidentKind.Announcement,
            Title = new() { ["en-US"] = "New sign-in page", ["fa-IR"] = "صفحه‌ی ورود جدید" },
            Text = new() { ["en-US"] = "Signing in got faster.", ["fa-IR"] = "ورود سریع‌تر شد." }
        }, TestContext.CancellationToken);

        await using var visitor = server.CreateAppClient();
        var publicStatus = visitor.GetController<IPublicStatusController>();

        var inPersian = await publicStatus.Get(page.Slug!, "fa-IR", TestContext.CancellationToken);
        Assert.AreEqual("صفحه‌ی ورود جدید", inPersian.History.Single().Title);
        Assert.IsFalse(inPersian.History.Single().Updates.Single().IsFallback);

        // A language the team didn't write in gets the page's main one, marked as such.
        var inGerman = await publicStatus.Get(page.Slug!, "de-DE", TestContext.CancellationToken);
        Assert.AreEqual("New sign-in page", inGerman.History.Single().Title);
        Assert.IsTrue(inGerman.History.Single().Updates.Single().IsFallback);

        // The main language is the one a post can't be without.
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => statusPages.Post(new()
        {
            MonitoringId = project.Id,
            Kind = ProjectIncidentKind.Incident,
            Title = new() { ["fa-IR"] = "کندی" },
            Text = new() { ["fa-IR"] = "بررسی می‌کنیم." }
        }, TestContext.CancellationToken));
    }

    [TestMethod]
    public async Task APage_Should_BeReadableAsFeedsABadgeAndAnEmbed_AndFollowedByPush()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);

        using var http = server.CreateRawHttpClient();

        Assert.Contains("<rss", await http.GetStringAsync($"api/v1/PublicStatus/Rss/{page.Slug}", TestContext.CancellationToken));
        Assert.Contains("http://www.w3.org/2005/Atom", await http.GetStringAsync($"api/v1/PublicStatus/Atom/{page.Slug}", TestContext.CancellationToken));
        Assert.Contains("\"indicator\":\"none\"", await http.GetStringAsync($"api/v1/PublicStatus/Summary/{page.Slug}", TestContext.CancellationToken), "Statuspage's shape, which other tools read.");
        Assert.Contains("BEGIN:VCALENDAR", await http.GetStringAsync($"api/v1/PublicStatus/Calendar/{page.Slug}", TestContext.CancellationToken));
        Assert.Contains("operational", await http.GetStringAsync($"api/v1/PublicStatus/Badge/{page.Slug}", TestContext.CancellationToken));
        Assert.DoesNotContain("createElement", await http.GetStringAsync($"api/v1/PublicStatus/Embed/{page.Slug}", TestContext.CancellationToken), "The embed shows nothing while all is well.");

        await using var visitor = server.CreateAppClient();
        var publicStatus = visitor.GetController<IPublicStatusController>();
        FollowStatusPageRequestDto browser = new() { Slug = page.Slug, Endpoint = "https://fcm.googleapis.com/fcm/send/status-page-test", P256dh = "BPublicKeyOfTheBrowser", Auth = "authSecret", Culture = "fa-IR" };

        await publicStatus.Follow(browser, TestContext.CancellationToken);
        Assert.AreEqual(1, (await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken)).FollowerCount);

        await publicStatus.Unfollow(browser, TestContext.CancellationToken);
        Assert.AreEqual(0, (await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken)).FollowerCount);
    }

    [TestMethod]
    public async Task ACustomersHostName_Should_LeadToTheirPage_AndBitFabricKeepsItsOwn()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);

        // As its TXT record and Cloudflare for SaaS leave it once the customer's CNAME is in place (See StatusPageHostNames). The test
        // database outlives a run, so each run's host name is its own.
        var hostname = $"status-{Guid.NewGuid():N}.customer.example";
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().StatusPages.IgnoreQueryFilters()
                .Where(statusPage => statusPage.Slug == page.Slug)
                .ExecuteUpdateAsync(setters => setters.SetProperty(statusPage => statusPage.CustomHostname, hostname)
                                                      .SetProperty(statusPage => statusPage.CustomHostnameVerifiedOn, DateTimeOffset.UtcNow)
                                                      .SetProperty(statusPage => statusPage.CustomHostnameState, "active"), TestContext.CancellationToken);
        }

        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.WebAppAddress };

        async Task<(HttpStatusCode Status, string? Location, string Html)> Get(string path, string? host)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Host = host;
            using var response = await http.SendAsync(request, TestContext.CancellationToken);
            return (response.StatusCode, response.Headers.Location?.ToString(), await response.Content.ReadAsStringAsync(TestContext.CancellationToken));
        }

        Assert.AreEqual($"/en-US/status/{page.Slug}", (await Get("/en-US/", hostname)).Location, "Their host's home page leads to the status page.");

        var onTheirHost = await Get($"/en-US/status/{page.Slug}", hostname);
        Assert.AreEqual(HttpStatusCode.OK, onTheirHost.Status, $"Sent to {onTheirHost.Location}");
        Assert.Contains("status-site", onTheirHost.Html);
        Assert.Contains("Customer app", onTheirHost.Html);

        Assert.AreEqual($"/fa-IR/status/{page.Slug}", (await Get("/fa-IR/", hostname)).Location);

        var inPersian = await Get($"/fa-IR/status/{page.Slug}", hostname);
        Assert.AreEqual(HttpStatusCode.OK, inPersian.Status);
        Assert.Contains("dir=\"rtl\"", inPersian.Html);

        var bitFabricsHome = await Get("/en-US/", null);
        Assert.AreEqual(HttpStatusCode.OK, bitFabricsHome.Status);
        Assert.DoesNotContain("status-site", bitFabricsHome.Html, "bit Fabric's own home page stays its own.");

        Assert.AreEqual($"/en-US/status/{page.Slug}", (await Get("/en-US/projects", hostname)).Location, "No other page of bit Fabric's shows on their host.");
    }

    [TestMethod]
    public async Task AnAddress_Should_BelongToOnePage_AndOwnHostNamesWaitForCloudflare()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp);
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var ownersPage = await owner.GetController<IStatusPagesController>().GetStatusPage((await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example")).Id, TestContext.CancellationToken);

        await using var other = await SignInWithATeamOfTheirOwn(server);
        var statusPages = other.GetController<IStatusPagesController>();
        var project = await Connect(other.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);

        Assert.AreNotEqual(ownersPage.Slug, page.Slug, "Another team's page of the same app gets an address of its own.");

        page.Slug = ownersPage.Slug;
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => statusPages.SaveStatusPage(page, TestContext.CancellationToken));

        page.Slug = "Not A Slug!";
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => statusPages.SaveStatusPage(page, TestContext.CancellationToken));

        // The test server has no Cloudflare for SaaS, so the page stays on bit Fabric's address.
        Assert.IsNull(page.CnameTarget);
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => statusPages.ConnectCustomHostname(new() { MonitoringId = project.Id, Hostname = "status.customer.example" }, TestContext.CancellationToken));
    }

    /// <summary>
    /// Every public answer of a page, in any language and format, is kept on the edge under one tag, and a change
    /// visitors must see at once purges it: without the purge the badge, the embed and summary.json readers see a new
    /// incident or maintenance late, and a moved or unpublished page lingers.
    /// </summary>
    [TestMethod]
    public async Task APagesPublicAnswers_Should_StayOnTheEdge_AndBePurgedWhenAnIncidentAMaintenanceOrThePageChanges()
    {
        var customerApp = new FakeCustomerApp();
        var purges = new PurgedTags();
        await using var server = await StartServer(customerApp, purges: purges);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        var statusPages = client.GetController<IStatusPagesController>();
        var incidents = client.GetController<IProjectIncidentsController>();
        var project = await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        var page = await statusPages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await statusPages.SaveStatusPage(page, TestContext.CancellationToken);

        using var http = server.CreateRawHttpClient();

        async Task<string> TagOf(string path)
        {
            using var response = await http.GetAsync($"api/v1/PublicStatus/{path}", TestContext.CancellationToken);
            response.EnsureSuccessStatusCode();

            Assert.IsNotNull(response.Headers.CacheControl, $"{path} says nothing to the caches.");
            Assert.IsTrue(response.Headers.CacheControl.Public, $"{path} isn't offered to the edge: {response.Headers.CacheControl}");
            Assert.IsGreaterThan(TimeSpan.Zero, response.Headers.CacheControl.SharedMaxAge ?? TimeSpan.Zero, $"{path} isn't kept on the edge: {response.Headers.CacheControl}");
            Assert.IsTrue(response.Headers.TryGetValues(AppResponseCachePolicy.CacheTagHeaderName, out var tags), $"{path} names no tag to purge it by.");

            // The first tag is the page's own; the second, every response's (See AppResponseCachePolicy.AllResponsesCacheTag).
            return string.Concat(tags).Split(',')[0];
        }

        var tag = await TagOf($"Get/{page.Slug}");
        foreach (var path in new[] { $"Get/{page.Slug}?language=fa-IR", $"GetProfile/{page.Slug}", $"Rss/{page.Slug}", $"Atom/{page.Slug}", $"Summary/{page.Slug}", $"Calendar/{page.Slug}", $"Badge/{page.Slug}", $"Embed/{page.Slug}" })
        {
            Assert.AreEqual(tag, await TagOf(path), $"{path} is kept under a tag of its own, which a purge of the page misses.");
        }

        async Task<T> Purged<T>(string change, Func<Task<T>> make)
        {
            purges.Reset();
            var result = await make();
            Assert.Contains(tag, purges.EvictedTags, $"{change} shows a minute late. Purged: [{string.Join(", ", purges.EvictedTags)}]");
            return result;
        }

        var incident = await Purged("An incident the team posts", () => statusPages.Post(new()
        {
            MonitoringId = project.Id,
            Kind = ProjectIncidentKind.Incident,
            Phase = ProjectIncidentPhase.Investigating,
            Title = new() { ["en-US"] = "Slow sign-in" },
            Text = new() { ["en-US"] = "We're looking into it." }
        }, TestContext.CancellationToken));
        incident = await Purged("An update to it", () => incidents.PostUpdate(new() { IncidentId = incident.Id, Phase = ProjectIncidentPhase.Identified, Text = "Found it.", Version = incident.Version }, TestContext.CancellationToken));
        await Purged("Resolving it", () => statusPages.Post(new()
        {
            MonitoringId = project.Id,
            IncidentId = incident.Id,
            Phase = ProjectIncidentPhase.Resolved,
            Text = new() { ["en-US"] = "Fixed." },
            Version = incident.Version
        }, TestContext.CancellationToken));

        // bit Fabric's own incident, opened by the second failing round and acknowledged by the team.
        customerApp.Fail("smtp", "The mail server didn't answer.");
        await Purged("An incident the rounds open", async () => { await Probe(server, project.Id); await Probe(server, project.Id); return true; });
        var opened = (await incidents.GetIncidents(project.Id, TestContext.CancellationToken)).Single(candidate => candidate.IsAutomatic && candidate.EndedAt is null);
        await Purged("Someone on it", () => incidents.Acknowledge(opened.Id, TestContext.CancellationToken));

        var now = DateTimeOffset.UtcNow;
        var window = await Purged("A maintenance scheduled", () => incidents.AddMaintenanceWindow(new() { MonitoringId = project.Id, Title = "Moving the database", StartsAt = now.AddDays(1), EndsAt = now.AddDays(1).AddHours(1) }, TestContext.CancellationToken));
        await Purged("A maintenance cancelled", async () => { await incidents.DeleteMaintenanceWindow(window.Id, window.Version, TestContext.CancellationToken); return true; });

        // The team's color, which the app's layout reads from GetProfile and wears around the page.
        var admin = await client.GetController<IUserController>().GetCurrentUser(TestContext.CancellationToken);
        await TestAccountUtils.Elevate(client, admin.Email!, TestContext.CancellationToken);
        var tenants = client.GetController<ITenantController>();
        var team = (await tenants.GetCurrentTenant(TestContext.CancellationToken))!;
        team.AccentColor = "#c2410c";
        await Purged("A new color of the team's", () => tenants.Update(team, TestContext.CancellationToken));

        page.Slug = $"moved-{Guid.NewGuid():N}";
        page = await Purged("Moving the page to a new address", () => statusPages.SaveStatusPage(page, TestContext.CancellationToken));

        tag = await TagOf($"Get/{page.Slug}");
        page.IsPublished = false;
        await Purged("Unpublishing", () => statusPages.SaveStatusPage(page, TestContext.CancellationToken));
    }

    /// <summary>Records the tags the api purges, which go to the CDN as well, and stores nothing.</summary>
    private sealed class PurgedTags : IOutputCacheStore
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<string> evicted = [];

        public string[] EvictedTags => [.. evicted];

        public void Reset() => evicted.Clear();

        public ValueTask EvictByTagAsync(string tag, CancellationToken cancellationToken)
        {
            evicted.Enqueue(tag);
            return ValueTask.CompletedTask;
        }

        public ValueTask<byte[]?> GetAsync(string key, CancellationToken cancellationToken) => ValueTask.FromResult<byte[]?>(null);

        public ValueTask SetAsync(string key, byte[] value, string[]? tags, TimeSpan validFor, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }
}
