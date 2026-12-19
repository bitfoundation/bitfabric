namespace Bit.Fabric.Tests.Features.Seo;

// DoNotParallelize: its server runs as Production, the one environment offered to search engines, and the environment is
// one for the whole process.
[TestClass, DoNotParallelize]
public partial class TheAppStaysOutOfSearchTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The app's host is kept out of search results: the pages people search for are the landing page's, whose crawling
    /// HomePageSeoTests covers (bitfabric-internal/specs/home-page.md). robots.txt still lets crawlers in, or they never
    /// read the header that keeps each page out, and names no sitemap; every page says noindex, the sign-in page too.
    /// </summary>
    [TestMethod]
    public async Task TheAppsPages_Should_StayOutOfSearchResults()
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build().Start(TestContext.CancellationToken);

        using var httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = server.WebAppAddress };

        using (var robots = await httpClient.GetAsync("robots.txt", TestContext.CancellationToken))
        {
            var text = await robots.Content.ReadAsStringAsync(TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, robots.StatusCode, $"robots.txt answered {(int)robots.StatusCode}.");
            Assert.Contains("User-agent: *", text, "robots.txt keeps crawlers out, so they never read that the pages aren't for search results.");
            Assert.DoesNotContain("Sitemap:", text, "robots.txt names a sitemap the app doesn't have.");
        }

        foreach (var page in new[] { PageUrls.SignIn, PageUrls.ForgotPassword, PageUrls.About })
        {
            using var response = await httpClient.GetAsync(Localized(page), TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{page} answered {(int)response.StatusCode} {response.Headers.Location}.");
            Assert.AreEqual("noindex", string.Join(",", response.Headers.TryGetValues("X-Robots-Tag", out var values) ? values : []), $"{page} is offered to search engines.");
        }
    }

    /// <summary>
    /// An address under /status that names no published status page answers 404 with the not-found page
    /// (bitfabric-internal/specs/monitoring.md, Status page): the page takes any name from its address, and Google indexed
    /// <c>/status/{Slug}</c>, which answered 200, in every language.
    /// </summary>
    [TestMethod]
    public async Task AnAddressThatNamesNoStatusPage_Should_AnswerNotFound()
    {
        await using var server = new AppTestServer { EnvironmentName = Environments.Production };
        await server.Build().Start(TestContext.CancellationToken);

        using var client = new HttpClient(new HttpClientHandler { UseCookies = false }) { BaseAddress = server.WebAppAddress };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");

        foreach (var path in new[] { "/en-US/status/no-such-page", "/fa-IR/status/no-such-page", "/status/%7BSlug%7D" })
        {
            using var response = await client.GetAsync(path, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode, $"{path} ends at {response.RequestMessage!.RequestUri} with {(int)response.StatusCode}.");
            Assert.Contains("<title>404</title>", await response.Content.ReadAsStringAsync(TestContext.CancellationToken), $"{path} shows the not-found page.");
        }
    }

    private static string Localized(string page) => CultureInfoManager.InvariantGlobalization ? page : $"/{CultureInfoManager.DefaultCulture.Name}{page}";
}
