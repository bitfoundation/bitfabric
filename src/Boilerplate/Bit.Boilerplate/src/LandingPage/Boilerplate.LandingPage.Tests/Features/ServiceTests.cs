using Boilerplate.LandingPage.Server.Features.StoreListing;
using Microsoft.Extensions.Logging;

namespace Boilerplate.LandingPage.Tests.Features;

[TestClass]
public class ServiceTests
{
    private static readonly FakeAppStore appStore = new();
    private static LandingTestServer server = default!;
    private static HttpClient client = default!;

    [ClassInitialize]
    public static async Task Start(TestContext testContext)
    {
        server = await new LandingTestServer().Start(after: services => services.AddHttpClient<AppStoreListingService>().ConfigurePrimaryHttpMessageHandler(() => appStore));
        client = server.CreateClient();
    }

    [ClassCleanup]
    public static async Task Stop()
    {
        client.Dispose();
        await server.DisposeAsync();
    }

    [TestMethod]
    public async Task TheRating_Should_BeLookedUpOnlyForTheSamplesOwnApps()
    {
        using var unknown = await client.GetAsync("api/store-listing/1234567890");

        Assert.AreEqual(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.DoesNotContain(uri => uri.Query.Contains("1234567890", StringComparison.Ordinal), appStore.Requests, "An id no sample has never reaches Apple.");

        if (LandingSites.All.Select(site => site.AppleAppId).FirstOrDefault(id => id is not null) is not { } appleAppId)
        {
            Assert.Inconclusive("No sample has an App Store id.");
            return;
        }

        var first = await client.GetFromJsonAsync($"api/store-listing/{appleAppId}", LandingJsonContext.Default.StoreListing);
        var second = await client.GetFromJsonAsync($"api/store-listing/{appleAppId}", LandingJsonContext.Default.StoreListing);

        Assert.AreEqual(1280, first!.RatingCount);
        Assert.IsNotNull(second);
        Assert.ContainsSingle(uri => uri.Query.Contains(appleAppId, StringComparison.Ordinal), appStore.Requests, "The lookup is cached.");
    }

    /// <summary>The page shows the rating in more than one place, and each keeps its listing for the browser.</summary>
    [TestMethod]
    public async Task AnAppWithRatings_Should_ShowItsRating_AndKeepEveryListingForTheBrowser()
    {
        var log = new RecordingErrorLog();

        var html = await SampleWithRatings(2, builder => builder.Logging.AddProvider(log));

        Assert.Contains("lp-rating", html);
        Assert.IsEmpty(log.Errors, string.Join(Environment.NewLine, log.Errors));
    }

    [TestMethod]
    public async Task AnAppWithoutRatings_Should_ShowNoRating()
    {
        var html = await SampleWithRatings(0);

        Assert.DoesNotContain("lp-rating", html);
        Assert.DoesNotContain("3.2.0", html);
    }

    [TestMethod]
    public async Task AQuestion_Should_BeAnsweredInStreamedEvents()
    {
        foreach (var site in (string[])[LandingSites.All[0].Key, LandingChatContext.Gallery])
        {
            var events = await Ask(site, "What does it cost?");

            Assert.IsInstanceOfType<BitAiMessageStartedEvent>(events[0], site);
            Assert.IsInstanceOfType<BitAiMessageCompletedEvent>(events[^1], site);
            Assert.IsGreaterThan(1, events.OfType<BitAiTextDeltaEvent>().Count(), $"{site}: the answer streams in pieces.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(string.Concat(events.OfType<BitAiTextDeltaEvent>().Select(delta => delta.Delta))), site);
        }
    }

    [TestMethod]
    [DataRow("ecommerce", 1001)]
    [DataRow("no-such-sample", 10)]
    public async Task AQuestionTheServerWontTake_Should_GetAnErrorTheVisitorCanRead(string site, int length)
    {
        var events = await Ask(site, new string('a', length));

        var error = (BitAiErrorEvent)events.Single();
        Assert.IsFalse(error.Error.IsRetryable, "Asking the same again gets the same answer.");
        Assert.IsFalse(string.IsNullOrWhiteSpace(error.Error.Message));
    }

    [TestMethod]
    public async Task AChatFromAnotherSite_Should_BeRefused()
    {
        var refused = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => Ask(LandingSites.All[0].Key, "Hi", origin: "https://attacker.example"));
        Assert.AreEqual(HttpStatusCode.Forbidden, refused.StatusCode);
    }

    [TestMethod]
    [DataRow("robots.txt")]
    [DataRow("sitemap.xml")]
    public async Task AForgedHost_Should_GetA400InsteadOfLinksToIt(string url)
    {
        var log = new RecordingErrorLog();
        await using var production = await new LandingTestServer().Start(builder => builder.Logging.AddProvider(log), environment: "Production");
        using var productionClient = production.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Host = "evil.example";

        using var response = await productionClient.SendAsync(request);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain("evil.example", await response.Content.ReadAsStringAsync());
        Assert.IsEmpty(log.Errors, string.Join(Environment.NewLine, log.Errors));
    }

    private static async Task<string> SampleWithRatings(int ratingCount, Action<WebApplicationBuilder>? before = null)
    {
        if (LandingSites.Find("ecommerce") is not { } sample)
        {
            Assert.Inconclusive("The sample that shows the rating is gone.");
            return string.Empty;
        }

        await using var store = await new LandingTestServer().Start(before, services => services.AddHttpClient<AppStoreListingService>().ConfigurePrimaryHttpMessageHandler(() => new FakeAppStore { RatingCount = ratingCount }));
        using var storeClient = store.CreateClient();

        return await storeClient.GetStringAsync(sample.Path.Length is 0 ? LandingRoutes.Home : sample.Path);
    }

    private static BitAiRequest Question(string site, string question)
    {
        var conversation = new BitAiConversation();
        conversation.AddMessage(BitAiRole.User, question);

        return new(conversation.Messages)
        {
            Context = new Dictionary<string, object?> { [LandingChatContext.Site] = site, [LandingChatContext.Culture] = "en-US" }
        };
    }

    /// <summary>Asks over the chat's WebSocket, the way the page does (See LandingAiTransport).</summary>
    private static async Task<List<BitAiEvent>> Ask(string site, string question, string? origin = null)
    {
        var transport = new BitAiWebSocketTransport(new Uri(server.Address, "api/chat"), new()
        {
            ConfigureSocket = (options, _) =>
            {
                options.SetRequestHeader("Origin", origin ?? server.Address.GetLeftPart(UriPartial.Authority));
                return ValueTask.CompletedTask;
            }
        });

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        List<BitAiEvent> events = [];

        await foreach (var evt in transport.StreamAsync(Question(site, question), timeout.Token))
        {
            events.Add(evt);
        }

        return events;
    }
}
