using System.Collections.Concurrent;
using System.Diagnostics;
using Bit.Fabric.Server.Api.Features.Evaluation;
using Bit.Fabric.Tests.Features.Chatbot;
using ZiggyCreatures.Caching.Fusion;
using static Bit.Fabric.Tests.Features.Chatbot.TestAiChatPanel;

namespace Bit.Fabric.Tests.Features.Evaluation;

/// <summary>What the assistant reads of the site and the license while one of them is down. DoNotParallelize: their cached copies are every test server's.</summary>
[TestClass, DoNotParallelize]
public class SiteContentTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AQuestion_Should_BeAnswered_WhileTheSiteAndGitHubDontAnswer()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = BuildServerWith(new TestChatClient(),
            configureTestApiAppServices: services => services.AddHttpClient(SiteContent.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => new NeverAnswers()),
            configureTestConfiguration: configuration => configuration["LandingPageUrl"] = $"https://{Guid.NewGuid():N}.example");
        await server.Start(cancellationToken);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = SetCurrentHttpContext(scope.ServiceProvider, server.WebAppAddress);
        var cache = scope.ServiceProvider.GetRequiredService<IFusionCache>();
        var licenseKey = $"SiteContent:{SiteContent.LicenseUrl}";

        await cache.RemoveAsync(licenseKey, token: cancellationToken);

        try
        {
            await using var panel = new TestAiChatPanel(scope.ServiceProvider, httpContext.User);

            var started = Stopwatch.GetTimestamp();
            var answer = await panel.Session.SubmitAsync("What does it cost?", [], cancellationToken);

            Assert.AreEqual("Hi, how can I help?", answer!.GetText(), $"The answer ended as {answer.Status}.");
            Assert.IsLessThan(TimeSpan.FromSeconds(20), Stopwatch.GetElapsedTime(started), "The two are read at the same time, for ten seconds at most.");
        }
        finally
        {
            await cache.RemoveAsync(licenseKey, token: CancellationToken.None);
        }
    }

    [TestMethod]
    public async Task TheSitesLastGoodCopy_Should_StayInUse_WhileTheSiteIsDown()
    {
        var cancellationToken = TestContext.CancellationToken;
        var site = new SiteThatGoesDown();
        var address = new Uri($"https://{Guid.NewGuid():N}.example");

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: services => services.AddHttpClient(SiteContent.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => site),
                           configureTestConfiguration: configuration => configuration["LandingPageUrl"] = address.ToString()).Start(cancellationToken);

        var siteContent = server.ApiApp.Services.GetRequiredService<SiteContent>();
        Assert.AreEqual("The site's pages.", await siteContent.All(address, cancellationToken));

        site.IsDown = true;

        // What the hour does: the entry runs out, and stays where a fail-safe finds it.
        await server.ApiApp.Services.GetRequiredService<IFusionCache>().ExpireAsync($"SiteContent:{new Uri(address, "/llms-full.txt")}", token: cancellationToken);

        Assert.AreEqual("The site's pages.", await siteContent.All(address, cancellationToken), "One failed read took the copy away.");
        Assert.IsGreaterThan(1, site.Requests, "The control: the site wasn't asked again.");

        Assert.IsNull(await siteContent.Page(address, "/never-read", cancellationToken), "A page never read has no copy.");
    }

    [TestMethod]
    public async Task AVersionsReleaseNotes_Should_BeRead_AndNothingButAPageOfTheSiteAskedFor()
    {
        var cancellationToken = TestContext.CancellationToken;
        var asked = new ConcurrentQueue<Uri>();

        await using var server = new LandingTestServer();
        await server.Build(configureTestAppServices: services => services.AddHttpClient(SiteContent.HttpClientName).AddHttpMessageHandler(() => new AskedFor(asked))).Start(cancellationToken);

        var siteContent = server.AppServer.ApiApp.Services.GetRequiredService<SiteContent>();

        Assert.Contains("What's new in bit Fabric 11.0.0-pre-26", await siteContent.Page(server.Address, "/releases/11.0.0-pre-26", cancellationToken) ?? "", "The assistant reads what a version brought.");
        Assert.AreSequenceEqual(new[] { new Uri(server.Address, "/releases/11.0.0-pre-26.txt") }, asked.ToArray());

        foreach (var address in new[] { "/../features", "/releases/../features", "/releases/11.0.0/..", "/.env", "/releases/11..0", "https://example.com/", "/features?x=1", "/features#x", "/%2e%2e/features", "/\\example.com" })
        {
            Assert.IsNull(await siteContent.Page(server.Address, address, cancellationToken), address);
        }

        Assert.HasCount(1, asked, "None of them was asked for.");

        Assert.IsNull(await siteContent.Page(server.Address, "//example.com/", cancellationToken));
        Assert.AreEqual(new Uri(server.Address, "/example.com.txt"), asked.Last(), "Two slashes name no other host.");
    }

    /// <summary>Keeps each address it passes on.</summary>
    private sealed class AskedFor(ConcurrentQueue<Uri> addresses) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            addresses.Enqueue(request.RequestUri!);
            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class NeverAnswers : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new UnreachableException();
        }
    }

    private sealed class SiteThatGoesDown : HttpMessageHandler
    {
        public bool IsDown;
        public int Requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.FromResult(IsDown ? new HttpResponseMessage(HttpStatusCode.BadGateway) : new(HttpStatusCode.OK) { Content = new StringContent("The site's pages.") });
        }
    }
}
