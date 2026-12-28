using System.Net;
using Bit.Fabric.Shared.Features.Monitoring;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>What a link shows where it is shared: chat apps and social networks read the head as it arrives, and run no script.</summary>
public partial class ProjectMonitoringTests
{
    private const string WhatsAppUserAgent = "WhatsApp/2.24.6.77 A";

    [TestMethod]
    public async Task AStatusPagesLink_Should_NameTheAppWhereItIsShared()
    {
        var customerApp = new FakeCustomerApp();
        await using var server = await StartServer(customerApp, configure: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true");
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var pages = owner.GetController<IStatusPagesController>();
        var project = await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var page = await pages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        page = await pages.SaveStatusPage(page, TestContext.CancellationToken);

        var head = await HeadOf(server, $"/en-US/status/{page.Slug}");

        Assert.AreEqual("Customer app status", MetaOf(head, "og:title"));
        Assert.Contains("Customer app", MetaOf(head, "og:description")!);
        Assert.Contains("<title>Customer app status</title>", head);
    }

    [TestMethod]
    public async Task AStatusPageOnTheTeamsHostName_WithNoPictureOfTheirs_Should_ShareNone()
    {
        var customerApp = new FakeCustomerApp();
        var cloudflare = new FakeCloudflare();
        await using var server = await StartServer(customerApp, cloudflare: cloudflare, configure: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true");
        await using var owner = await SignInWithATeamOfTheirOwn(server);
        var pages = owner.GetController<IStatusPagesController>();
        var project = await Connect(owner.GetController<IMonitoringsController>(), customerApp, "customer.example");
        var page = await pages.GetStatusPage(project.Id, TestContext.CancellationToken);
        page.IsPublished = true;
        await pages.SaveStatusPage(page, TestContext.CancellationToken);

        var hostname = $"status-{Guid.NewGuid():N}.customer.example";
        page = await pages.ConnectCustomHostname(new() { MonitoringId = project.Id, Hostname = hostname }, TestContext.CancellationToken);
        cloudflare.Publish(page.CustomHostnameVerificationRecord!, page.CustomHostnameVerificationToken!);
        await pages.RefreshCustomHostname(project.Id, TestContext.CancellationToken);
        page = await pages.RefreshCustomHostname(project.Id, TestContext.CancellationToken);
        Assert.AreEqual("active", page.CustomHostnameState);

        var head = await HeadOf(server, $"/en-US/status/{page.Slug}", hostname);

        Assert.AreEqual("Customer app", MetaOf(head, "og:site_name"));
        Assert.IsNull(MetaOf(head, "og:image"), "bit Fabric's card is on a page that names bit Fabric nowhere.");
        Assert.AreEqual("summary", MetaOf(head, "twitter:card"));
    }

    [TestMethod]
    public async Task TheAppsAddress_Should_SayWhatItIsWhereItIsShared()
    {
        await using var server = await StartServer(new FakeCustomerApp(), configure: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true");

        var head = await HeadOf(server, "/en-US/");

        Assert.AreEqual("bit Fabric", MetaOf(head, "og:title"));
        Assert.Contains("<title>bit Fabric</title>", head);
    }

    /// <summary>The head as the first part of the answer brings it, which is all a chat app reads.</summary>
    private async Task<string> HeadOf(AppTestServer server, string path, string? host = null)
    {
        using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = host is null }) { BaseAddress = server.WebAppAddress };
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("User-Agent", WhatsAppUserAgent);
        request.Headers.Host = host;

        using var response = await http.SendAsync(request, TestContext.CancellationToken);
        Assert.IsTrue(response.StatusCode is HttpStatusCode.OK or HttpStatusCode.Unauthorized, $"{path}: {response.StatusCode}");

        var html = await response.Content.ReadAsStringAsync(TestContext.CancellationToken);

        return WebUtility.HtmlDecode(html[..html.IndexOf("</head>", StringComparison.Ordinal)]);
    }

    private static string? MetaOf(string head, string name)
        => Regex.Match(head, $"""<meta (?:property|name)="{Regex.Escape(name)}" content="(?<content>[^"]*)" """.TrimEnd()) is { Success: true } match ? match.Groups["content"].Value : null;
}
