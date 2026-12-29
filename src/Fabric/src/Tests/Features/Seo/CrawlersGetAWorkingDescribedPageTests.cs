using Bit.Fabric.Tests.Features.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Bit.Fabric.Tests.Features.Seo;

[TestClass]
public partial class CrawlersGetAWorkingDescribedPageTests
{
    private const string GooglebotUserAgent = "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)";

    /// <summary>What the Lighthouse CLI sends: no search engine's name in it, so it stands for a benchmark alone.</summary>
    private const string LighthouseUserAgent =
        "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36 Chrome-Lighthouse";

    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    private const string BlazorBootScript = "_framework/bit.blazor.web.es2019.js";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A crawler or a benchmark gets a page that works and says what it is: with pre-rendering on, the rendered page without
    /// the scripts it has no use for, never streamed half-done; with nothing pre-rendered, always the scripts, or Googlebot
    /// gets a blank page. That script-less page is never stored where an ordinary visitor would be served it, a person's
    /// browser carrying a vendor's name is never taken for a crawler, and only Production is offered to search engines, though
    /// not the app's host, whose public pages are the landing page's. Each page describes itself: its content, one canonical
    /// address and an alternate per language, links in its own culture, link-preview tags, and noindex where it is a step of a
    /// flow.
    /// </summary>
    [TestMethod]
    public async Task CrawlersGetAWorkingDescribedPage()
    {
        // Browsers that append a vendor's name to an ordinary Chrome user agent are people, served a page that boots.
        foreach (var userAgent in new[]
        {
            "Mozilla/5.0 (Linux; Android 13; K) AppleWebKit/537.36 (KHTML, like Gecko) Version/4.0 Chrome/116.0.0.0 Mobile DuckDuckGo/5 Safari/537.36",
            "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 DuckDuckGo/7 Safari/604.1"
        })
        {
            Assert.IsFalse(RequestWith(userAgent).IsCrawlerClient(), $"'{userAgent}' is a person's browser, served a page that never boots.");
            Assert.IsFalse(RequestWith(userAgent).IsLightHouseRequest(), userAgent);
        }

        Assert.IsTrue(RequestWith("Mozilla/5.0 (compatible; DuckDuckBot-Https/1.1; https://duckduckgo.com/duckduckbot)").IsCrawlerClient(), "DuckDuckGo's own crawler is taken for a person.");

        // Only Production is offered to search engines, so a Test deployment never competes with it.
        foreach (var (environment, isKeptOut) in new[] { ("Test", true), ("Staging", true), (Environments.Production, false) })
        {
            using var response = await SendThroughSecurityHeaders(environment);

            Assert.AreEqual(isKeptOut, response.Headers.Contains("X-Robots-Tag"), $"{environment} is {(isKeptOut ? "offered to" : "kept out of")} search results.");
        }

        await using (var server = await StartServer(configuration => configuration["WebAppRender:PrerenderEnabled"] = "true"))
        {
            using var httpClient = NoRedirectClient(server);

            var crawlerPage = await GetPage(httpClient, PageUrls.About, GooglebotUserAgent);
            Assert.Contains(AboutMessage(CultureInfo.InvariantCulture), WebUtility.HtmlDecode(crawlerPage), "A crawler that runs no scripts reads nothing of the page.");
            Assert.DoesNotContain(BlazorBootScript, crawlerPage, "A crawler is served a payload it has no use for.");

            var benchmarkPage = await GetPage(httpClient, PageUrls.About, LighthouseUserAgent);
            Assert.DoesNotContain(BlazorBootScript, benchmarkPage, "A benchmark measures the scripts rather than the page.");

            var browserPage = await GetPage(httpClient, PageUrls.About, BrowserUserAgent);
            Assert.Contains(BlazorBootScript, browserPage, "An ordinary browser gets a page that never boots.");

            // A signed-in visitor's page awaits her profile, so it streams in every configuration.
            var signedIn = await SignedInCookie(server);
            Assert.DoesNotContain("<blazor-ssr", await GetPage(httpClient, PageUrls.About, LighthouseUserAgent, signedIn), "A benchmark is streamed blocks it has no script to apply, and measures half a page.");
            Assert.Contains("<blazor-ssr", await GetPage(httpClient, PageUrls.About, BrowserUserAgent, signedIn), "An ordinary visitor isn't streamed to, so the benchmark's assertion above means nothing.");

            // What a link to a page shows where it is shared, read by unfurlers that run no scripts.
            using (var about = await httpClient.GetAsync(CulturePath(PageUrls.About), TestContext.CancellationToken))
            {
                Assert.AreEqual(HttpStatusCode.OK, about.StatusCode);
                var html = WebUtility.HtmlDecode(await about.Content.ReadAsStringAsync(TestContext.CancellationToken));

                Assert.AreEqual(AppStrings.ResourceManager.GetString(nameof(AppStrings.About), CultureInfo.InvariantCulture), MetaContent(html, "property", "og:title"));
                Assert.IsFalse(string.IsNullOrWhiteSpace(MetaContent(html, "name", "description")), "The page has no description for search results.");
                Assert.AreEqual(MetaContent(html, "name", "description"), MetaContent(html, "property", "og:description"));
                Assert.AreEqual(CanonicalHref(html), MetaContent(html, "property", "og:url"));
                Assert.IsTrue(Uri.TryCreate(MetaContent(html, "property", "og:image"), UriKind.Absolute, out var image) && image.Authority == server.WebAppAddress.Authority,
                    "A shared link shows no picture: og:image isn't an absolute address the app serves.");
                Assert.DoesNotMatchRegex(NoIndexMeta(), html, "The page itself is no step of a flow.");
                Assert.IsTrue(about.Headers.Contains("X-Robots-Tag"), "The app's host is offered to search engines, which the landing page's pages are for.");
            }

            // A step of a flow or a troubleshooting page stays out of search results, and still describes itself.
            using (var diagnostic = await httpClient.GetAsync(CulturePath(PageUrls.Diagnostic), TestContext.CancellationToken))
            {
                Assert.AreEqual(HttpStatusCode.OK, diagnostic.StatusCode);
                var html = WebUtility.HtmlDecode(await diagnostic.Content.ReadAsStringAsync(TestContext.CancellationToken));

                Assert.MatchesRegex(NoIndexMeta(), html, "The diagnostic page is offered to search engines.");
                Assert.IsTrue(diagnostic.Headers.Contains("X-Robots-Tag"), "The diagnostic page is offered to search engines.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(MetaContent(html, "name", "description")), "The diagnostic page has no description.");
                Assert.IsNotNull(CanonicalHref(html), "The diagnostic page has no canonical address.");
            }

            if (CultureInfoManager.InvariantGlobalization is false)
            {
                var origin = server.WebAppAddress.ToString().TrimEnd('/');
                var defaultCulture = CultureInfoManager.DefaultCulture.Name;
                var cultures = CultureInfoManager.SupportedCultures.Select(supported => supported.Culture).ToArray();

                // One address per page, the trailing slash folded in, and an alternate in every
                // language, or search engines split the page's rank.
                foreach (var (path, canonical, bare) in new[]
                {
                    ($"/{defaultCulture}{PageUrls.About}/", $"{origin}/{defaultCulture}{PageUrls.About}", PageUrls.About),
                    ($"/{defaultCulture}{PageUrls.About}", $"{origin}/{defaultCulture}{PageUrls.About}", PageUrls.About),
                })
                {
                    using var request = new HttpRequestMessage(HttpMethod.Get, path);
                    request.Headers.Add("X-Forwarded-Prefix", "/elsewhere"); // Anyone can send it, so it names no address of the app's.
                    using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);
                    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{path} answered {(int)response.StatusCode} {response.Headers.Location}.");
                    var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(TestContext.CancellationToken));

                    Assert.AreEqual(canonical, CanonicalHref(html), $"{path}'s canonical address.");

                    var alternates = Regex.Matches(html, "<link rel=\"alternate\" hreflang=\"(?<lang>[^\"]+)\" href=\"(?<href>[^\"]+)\"")
                        .ToDictionary(match => match.Groups["lang"].Value, match => match.Groups["href"].Value);

                    foreach (var culture in cultures)
                    {
                        Assert.Contains($"{origin}/{culture.Name}{bare}", alternates.Values, $"{path} names no alternate in {culture.Name}.");
                    }
                    Assert.AreEqual($"{origin}{bare}", alternates.GetValueOrDefault("x-default"), $"{path}'s x-default.");
                }

                // A right-to-left language, if the app has one, else any other: rendered in it, saying so, with links that
                // stay in it rather than leading a crawler to the default language through a redirect.
                var otherCulture = cultures.FirstOrDefault(culture => culture.TextInfo.IsRightToLeft) ?? cultures.FirstOrDefault(culture => culture.Name != defaultCulture);

                if (otherCulture is not null)
                {
                    var html = WebUtility.HtmlDecode(await GetPage(httpClient, $"/{otherCulture.Name}{PageUrls.About}", GooglebotUserAgent));

                    Assert.Contains(AboutMessage(otherCulture), html, $"The {otherCulture.Name} page isn't pre-rendered in {otherCulture.Name}.");
                    Assert.Contains($"lang=\"{otherCulture.Name}\"", html, "A screen reader guesses the page's language.");
                    if (otherCulture.TextInfo.IsRightToLeft)
                    {
                        Assert.Contains("dir=\"rtl\"", html, "A right-to-left page is laid out left to right until the app starts.");
                    }
                }

                foreach (var culture in new[] { defaultCulture, otherCulture?.Name }.OfType<string>())
                {
                    var path = $"/{culture}{PageUrls.About}";
                    var html = await GetPage(httpClient, path, GooglebotUserAgent);

                    var links = Regex.Matches(html, "<a\\b[^>]*?\\bhref=\"(?<href>/[^\"]*)\"")
                        .Select(match => WebUtility.HtmlDecode(match.Groups["href"].Value))
                        .Where(href => href.StartsWith("//", StringComparison.Ordinal) is false && Path.HasExtension(href.Split('?', '#')[0]) is false)
                        .Distinct()
                        .ToArray();

                    foreach (var link in links)
                    {
                        Assert.StartsWith($"/{culture}/", link, $"{path} links to {link}, which a crawler is redirected from.");
                    }
                }
            }
        }

        // The shipped default renders nothing on the server, so the scripts are all that can produce the page.
        await using (var server = await StartServer(configuration => configuration["WebAppRender:PrerenderEnabled"] = "false"))
        {
            using var httpClient = NoRedirectClient(server);

            foreach (var userAgent in new[] { GooglebotUserAgent, LighthouseUserAgent, BrowserUserAgent })
            {
                Assert.Contains(BlazorBootScript, await GetPage(httpClient, PageUrls.About, userAgent), $"'{userAgent}' gets a page with no content and no way to fetch any.");
            }
        }

        // BlazorSsr renders the whole page on the server, so a crawler gets it without scripts or a loading shell.
        await using (var server = await StartServer(configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorSsr)))
        {
            var html = await GetPage(NoRedirectClient(server), PageUrls.About, GooglebotUserAgent);

            Assert.Contains(AboutMessage(CultureInfo.InvariantCulture), WebUtility.HtmlDecode(html), "Under BlazorSsr a crawler gets a page without its content.");
            Assert.DoesNotContain(BlazorBootScript, html);
            Assert.DoesNotContain("bit-lds-wrapper", html, "A page rendered whole is covered by a loading shell.");
        }

        await using (var server = await StartServer(configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = "true";
            configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
        }))
        {
            using var httpClient = NoRedirectClient(server);

            // Nothing in the cache key varies by user agent, so a stored script-less page would be served to every visitor
            // for the whole cache period, as a shell that never boots.
            foreach (var userAgent in new[] { LighthouseUserAgent, GooglebotUserAgent })
            {
                var cacheDecision = await GetCacheDecision(httpClient, PageUrls.About, userAgent);

                Assert.Contains("Output:-1", cacheDecision, $"The script-less page served to '{userAgent}' is stored in the output cache.");
                Assert.Contains("Edge:-1", cacheDecision, $"The script-less page served to '{userAgent}' is offered to the CDN.");
            }

            Assert.DoesNotContain("Output:-1", await GetCacheDecision(httpClient, PageUrls.About, BrowserUserAgent), "An ordinary visitor's page isn't cached at all, so the exclusion above proves nothing.");
        }
    }

    private async Task<AppTestServer> StartServer(Action<ConfigurationManager> configure)
    {
        var server = new AppTestServer();

        await server.Build(configureTestServices: services => services.FakeExternalStatistics(), configureTestConfiguration: configure)
            .Start(TestContext.CancellationToken);

        return server;
    }

    /// <summary>The cookie a browser holds once signed in, here to a new account.</summary>
    private async Task<string> SignedInCookie(AppTestServer server)
    {
        await using var client = server.CreateAppClient();
        await TestAccountUtils.CreateAndSignIn(client, TestContext.CancellationToken);

        return $"access_token={await client.Services.GetRequiredService<IStorageService>().GetItem("access_token")}";
    }

    /// <summary>A bare client that follows no redirect: what a crawler reads is what the server wrote.</summary>
    private static HttpClient NoRedirectClient(AppTestServer server) =>
        new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { BaseAddress = server.WebAppAddress };

    /// <summary><paramref name="page"/> under the default culture, where the build is culture-prefixed.</summary>
    private static string CulturePath(string page) => CultureInfoManager.InvariantGlobalization ? page : $"/{CultureInfoManager.DefaultCulture.Name}{page}";

    private static string AboutMessage(CultureInfo culture) => AppStrings.ResourceManager.GetString(nameof(AppStrings.AboutThisAppTitle), culture)!;

    private async Task<string> GetPage(HttpClient httpClient, string path, string userAgent, string? cookie = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (cookie is not null)
            request.Headers.Add("Cookie", cookie);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        // A page without its culture redirects to its culture's on a culture-prefixed build.
        if (response.StatusCode is HttpStatusCode.Found && response.Headers.Location is { } location)
            return await GetPage(httpClient, location.ToString(), userAgent, cookie);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, $"{path} answered {(int)response.StatusCode}.");

        return await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
    }

    /// <summary>
    /// What <c>AppResponseCachePolicy</c> decided for the request, in <c>App-Cache-Response</c>: <c>-1</c> for a layer means
    /// that layer was off for it.
    /// </summary>
    private async Task<string> GetCacheDecision(HttpClient httpClient, string path, string userAgent)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);

        using var response = await httpClient.SendAsync(request, TestContext.CancellationToken);

        if (response.StatusCode is HttpStatusCode.Found && response.Headers.Location is { } location)
            return await GetCacheDecision(httpClient, location.ToString(), userAgent);

        Assert.IsTrue(response.Headers.TryGetValues("App-Cache-Response", out var decision), $"{path} reports no caching decision.");

        return string.Concat(decision);
    }

    /// <summary>Hosts <c>UseSecurityHeaders</c> alone in <paramref name="environment"/>: it doesn't run in Development, which the test server is.</summary>
    private async Task<HttpResponseMessage> SendThroughSecurityHeaders(string environment)
    {
        var address = AppTestServer.GenerateServerUrl("127.0.0.1");

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseUrls(address);
        builder.Logging.ClearProviders();

        await using var app = builder.Build();

        app.UseSecurityHeaders();
        app.MapGet("/", () => "ok");

        await app.StartAsync(TestContext.CancellationToken);

        try
        {
            using var httpClient = new HttpClient { BaseAddress = new Uri(address) };

            return await httpClient.GetAsync("/", TestContext.CancellationToken);
        }
        finally
        {
            await app.StopAsync(TestContext.CancellationToken);
        }
    }

    private static HttpRequest RequestWith(string userAgent)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.UserAgent = userAgent;
        return httpContext.Request;
    }

    private static string? MetaContent(string html, string attribute, string name)
    {
        var match = Regex.Match(html, $"""<meta {attribute}="{Regex.Escape(name)}" content="(?<content>[^"]*)""", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups["content"].Value : null;
    }

    private static string? CanonicalHref(string html)
    {
        var match = Regex.Match(html, """<link rel="canonical" href="(?<href>[^"]*)""", RegexOptions.IgnoreCase);
        return match.Success ? match.Groups["href"].Value : null;
    }

    /// <summary>Razor writes a tag whose attributes are all literal without the closing slash, so either form is accepted.</summary>
    [GeneratedRegex("""<meta name="robots" content="noindex"\s*/?>""", RegexOptions.IgnoreCase)]
    private static partial Regex NoIndexMeta();
}
