using System.Net;
using System.Text.Json;
using Bit.Fabric.Server.Api.Infrastructure.Data;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Monitoring.Dtos;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// A status page on a team's own host name, with the team's brand and nothing of bit Fabric's (bitfabric-internal/specs/monitoring.md,
/// White-labeling): the host name serves only once its TXT record proves it is the team's.
/// </summary>
public partial class ProjectMonitoringTests
{
    [TestMethod]
    public async Task AHostName_Should_ServeOnlyTheTeamThatProvedItsTheirs_WithTheirBrandAndNoneOfBitFabrics()
    {
        var customerApp = new FakeCustomerApp();
        var cloudflare = new FakeCloudflare();
        await using var server = await StartServer(customerApp, cloudflare: cloudflare);

        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var ownersPages = owner.GetController<IStatusPagesController>();
        var project = await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var page = await ownersPages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await ownersPages.SaveStatusPage(page, TestContext.CancellationToken);

        // The test database outlives a run, so each run's host name is its own.
        var hostname = $"status-{Guid.NewGuid():N}.customer.example";
        var record = StatusPageSettingsDto.VerificationRecordOf(hostname);

        page = await ownersPages.ConnectCustomHostname(new() { MonitoringId = project.Id, Hostname = hostname.ToUpperInvariant() }, TestContext.CancellationToken);
        Assert.AreEqual(hostname, page.CustomHostname);
        Assert.AreEqual(record, page.CustomHostnameVerificationRecord);
        var ownersToken = page.CustomHostnameVerificationToken;
        Assert.IsNotNull(ownersToken);
        Assert.IsEmpty(cloudflare.Created, "Nothing reaches Cloudflare before the host name is proved the team's.");

        // Another team may claim the same host name: a claim alone changes nothing for anyone.
        await using var squatter = await SignInWithATeamOfTheirOwn(server);
        var squattersPages = squatter.GetController<IStatusPagesController>();
        var squattersProject = await Connect(squatter.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var squattersPage = await squattersPages.ConnectCustomHostname(new() { MonitoringId = squattersProject.Id, Hostname = hostname }, TestContext.CancellationToken);
        Assert.AreNotEqual(ownersToken, squattersPage.CustomHostnameVerificationToken);

        await Assert.ThrowsExactlyAsync<BadRequestException>(() => ownersPages.RefreshCustomHostname(project.Id, TestContext.CancellationToken), "No TXT record yet.");

        cloudflare.Publish(record, ownersToken);
        page = await ownersPages.RefreshCustomHostname(project.Id, TestContext.CancellationToken);
        Assert.IsNull(page.CustomHostnameVerificationToken, "Verified: only the CNAME step is left.");
        Assert.AreEqual("pending", page.CustomHostnameState, "Cloudflare's word until the CNAME and the certificate are in place.");
        Assert.AreSequenceEqual(new[] { hostname }, cloudflare.Created.ToArray());

        // Even with its own value in the DNS too, the squatter can't take a host name another team proved first.
        cloudflare.Publish(record, squattersPage.CustomHostnameVerificationToken!);
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => squattersPages.RefreshCustomHostname(squattersProject.Id, TestContext.CancellationToken));
        Assert.HasCount(1, cloudflare.Created);

        page = await ownersPages.RefreshCustomHostname(project.Id, TestContext.CancellationToken);
        Assert.AreEqual("active", page.CustomHostnameState);
        Assert.AreEqual($"https://{hostname}", page.PublicUrl);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.Tenants
                .Where(tenant => dbContext.StatusPages.IgnoreQueryFilters().Any(statusPage => statusPage.Slug == page.Slug && statusPage.TenantId == tenant.Id))
                .ExecuteUpdateAsync(setters => setters.SetProperty(tenant => tenant.AccentColor, "#0f766e")
                                                      .SetProperty(tenant => tenant.WebsiteUrl, "https://customer.example"), TestContext.CancellationToken);
        }

        var shown = await server.CreateAppClient().GetController<IPublicStatusController>().Get(page.Slug!, "en-US", TestContext.CancellationToken);
        Assert.AreEqual("#0f766e", shown.AccentColor);
        Assert.AreEqual("https://customer.example", shown.TeamWebsite);
        Assert.AreEqual(hostname, shown.OwnHostName);

        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server.WebAppAddress };

        async Task<string> Html(string path, string? host)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Host = host;
            using var response = await http.SendAsync(request, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, path);
            return await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
        }

        var onTheirHost = await Html("/en-US/", hostname);
        Assert.Contains("status-site", onTheirHost);
        Assert.Contains("--bit-clr-pri:#0f766e", onTheirHost, "The team's color.");
        Assert.DoesNotContain("https://bitfabric.co", onTheirHost, "Nothing on their host names bit Fabric.");
        Assert.DoesNotContain("favicon.ico", onTheirHost);
        Assert.DoesNotContain("manifest.json", onTheirHost);
        Assert.DoesNotContain("content=\"bit Fabric\"", onTheirHost);
        Assert.DoesNotContain("bit-bswup", onTheirHost, "No service worker of bit Fabric's installs on their host.");
        Assert.DoesNotContain("bit.blazor.web", onTheirHost, "Their status page runs none of bit Fabric's scripts.");
        Assert.DoesNotContain("bit-belemetry", onTheirHost, "Their visitors' browsers report nothing to bit Fabric.");

        // The page under its own path too, which its canonical link names.
        Assert.DoesNotContain("favicon.ico", await Html($"/en-US/status/{page.Slug}", hostname));

        // Any other page of bit Fabric's, another team's status page and the not-found page included, goes to theirs.
        foreach (var (path, home) in new[] { ("/en-US/projects", "/en-US/"), ("/en-US/sign-in", "/en-US/"), ("/en-US/not-found", "/en-US/"), ($"/en-US/status/{squattersPage.Slug}", "/en-US/") })
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, path);
            request.Headers.Host = hostname;
            using var response = await http.SendAsync(request, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode, path);
            Assert.IsNotNull(response.Headers.Location, path);
            Assert.AreEqual(home, response.Headers.Location.OriginalString, path);
        }

        var onBitFabric = await Html($"/en-US/status/{page.Slug}", null);
        Assert.Contains("--bit-clr-pri:#0f766e", onBitFabric, "The team's brand is on its page wherever it's read.");
        Assert.Contains("https://bitfabric.co", onBitFabric, "On bit Fabric's own address, the page says who watches it.");
    }

    [TestMethod]
    public async Task AHostName_Should_BeConnectedAndCheckedThroughTheTools()
    {
        var customerApp = new FakeCustomerApp();
        var cloudflare = new FakeCloudflare();
        await using var server = await StartServer(customerApp, cloudflare: cloudflare);
        await using var client = await SignInWithATeamOfTheirOwn(server);
        await Connect(client.GetController<IMonitoringsController>(), customerApp, "customer.example");

        await using var mcp = await ConnectToMcp(server, await AccessTokenOf(client));

        var hostname = $"status-{Guid.NewGuid():N}.customer.example";
        var claimed = await Call(mcp, "ConnectStatusPageHostName", new() { ["project"] = "Customer app", ["hostName"] = hostname });
        Assert.AreEqual(hostname, claimed.GetProperty("hostName").GetString());
        Assert.AreEqual("unverified", claimed.GetProperty("state").GetString());
        var records = claimed.GetProperty("records").EnumerateArray().ToArray();
        Assert.AreSequenceEqual(new[] { "TXT", "CNAME" }, records.Select(r => r.GetProperty("type").GetString()).ToArray());
        Assert.AreEqual("pages.bitfabric.test", records[1].GetProperty("value").GetString());

        var notYet = await Call(mcp, "CheckStatusPageHostName", new() { ["project"] = "Customer app" });
        Assert.IsFalse(string.IsNullOrWhiteSpace(notYet.GetProperty("message").GetString()), "The tool says what is still missing.");

        cloudflare.Publish(records[0].GetProperty("name").GetString()!, records[0].GetProperty("value").GetString()!);
        var verified = await Call(mcp, "CheckStatusPageHostName", new() { ["project"] = "Customer app" });
        Assert.AreEqual("pending", verified.GetProperty("state").GetString());

        var active = await Call(mcp, "CheckStatusPageHostName", new() { ["project"] = "Customer app" });
        Assert.AreEqual("active", active.GetProperty("state").GetString());

        var read = await Call(mcp, "GetStatusPage", new() { ["project"] = "Customer app" });
        Assert.AreEqual(hostname, read.GetProperty("ownHostName").GetString());
        Assert.AreEqual("active", read.GetProperty("ownHostNameState").GetString());
        Assert.AreEqual(JsonValueKind.Array, read.GetProperty("ownHostNameRecords").ValueKind);
    }
}
