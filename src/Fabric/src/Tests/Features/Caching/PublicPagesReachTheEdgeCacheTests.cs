using Bit.Fabric.LandingPage.Client.Infrastructure;

namespace Bit.Fabric.Tests.Features.Caching;

/// <summary>
/// <c>DoNotParallelize</c>: the servers run as Production, where the caching headers are sent, and the environment is one
/// value for the whole test process.
/// </summary>
[TestClass, DoNotParallelize]
public class PublicPagesReachTheEdgeCacheTests
{
    private const string BrowserUserAgent =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// With caching on, a public page is one a CDN can keep: offered to shared caches, complete rather than streamed half a
    /// page at a time, and without a <c>Set-Cookie</c>, which makes a CDN such as Cloudflare skip its cache for every
    /// visitor, whatever <c>s-maxage</c> says. A versioned asset tells a CDN not to re-encode it. Where no shared cache sits,
    /// the page still remembers the visitor's language in its cookie.
    /// </summary>
    [TestMethod]
    public async Task PublicPagesReachTheEdgeCache()
    {
        await using (var server = new AppTestServer { EnvironmentName = Environments.Production })
        {
            await server.Build(
                configureTestServices: services => services.FakeExternalStatistics(),
                configureTestConfiguration: configuration =>
                {
                    configuration["WebAppRender:PrerenderEnabled"] = "true";
                    configuration["ResponseCaching:EnableOutputCaching"] = "true";
                    configuration["ResponseCaching:EnableCdnEdgeCaching"] = "true";
                }).Start(TestContext.CancellationToken);

            using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };

            // The app's public page, the same for every visitor (See [AppResponseCache] on it).
            foreach (var path in new[] { PageUrls.About })
            {
                // Read as it arrives: a client that waits for a streamed response to finish can't tell it was streamed.
                using var page = await GetAsBrowser(visitor, path);

                var html = await page.Content.ReadAsStringAsync(TestContext.CancellationToken);

                Assert.Contains("<main", html, $"{path} wasn't pre-rendered.");
                Assert.DoesNotContain("<blazor-ssr", html, StringComparison.OrdinalIgnoreCase, $"{path} is streamed, so the stored copy every later visitor gets is half of it.");

                if (CultureInfoManager.InvariantGlobalization is false)
                {
                    // Only a culture-prefixed address is one page for everyone, which is what makes it the CDN's to keep.
                    Assert.IsNotNull(page.Headers.CacheControl, $"{path} isn't offered to the CDN.");
                    Assert.IsTrue(page.Headers.CacheControl.Public && page.Headers.CacheControl.SharedMaxAge > TimeSpan.Zero, $"{path} isn't offered to the CDN: {page.Headers.CacheControl}");

                    Assert.IsFalse(page.Headers.Contains("Set-Cookie"),
                        $"{path}, offered to the CDN, carries a cookie, so the CDN keeps none of the site's pages: {string.Join(", ", page.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [])}");
                }
            }

            using (var asset = await GetAsBrowser(visitor, "_framework/bit.blazor.web.es2019.js?v=1"))
            {
                Assert.AreEqual(HttpStatusCode.OK, asset.StatusCode);
                Assert.IsNotNull(asset.Headers.CacheControl, "A versioned asset has no Cache-Control.");
                Assert.IsTrue(asset.Headers.CacheControl.NoTransform, $"A CDN may re-encode a versioned asset, and serve its own, larger copy: {asset.Headers.CacheControl}");
            }
        }

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            await using var server = new AppTestServer { EnvironmentName = Environments.Production };
            await server.Build(
                configureTestServices: services => services.FakeExternalStatistics(),
                configureTestConfiguration: configuration =>
                {
                    configuration["WebAppRender:PrerenderEnabled"] = "true";
                    configuration["ResponseCaching:EnableOutputCaching"] = "false";
                    configuration["ResponseCaching:EnableCdnEdgeCaching"] = "false";
                }).Start(TestContext.CancellationToken);

            using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };
            using var page = await GetAsBrowser(visitor, PageUrls.About);

            Assert.IsTrue(page.Headers.TryGetValues("Set-Cookie", out var cookies), "A page no shared cache keeps no longer remembers the visitor's language.");
            Assert.Contains(cookie => cookie.StartsWith(CultureService.CultureCookieName, StringComparison.Ordinal), cookies, "A page no shared cache keeps no longer remembers the visitor's language.");
        }
    }

    /// <summary>
    /// bitfabric.co's pages, each the same for every visitor (See [LandingResponseCache] on each), are pages a CDN can keep
    /// too: offered to shared caches, complete, and without a <c>Set-Cookie</c>.
    /// </summary>
    [TestMethod]
    public async Task TheSitesPagesReachTheEdgeCache()
    {
        await using var server = new LandingTestServer(environmentName: Environments.Production);
        await server.Build().Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.Address };

        foreach (var path in new[] { LandingRoutes.Home, LandingRoutes.Features, LandingRoutes.Pricing, LandingRoutes.Cli, LandingRoutes.NewProject, LandingRoutes.SetupProject })
        {
            using var page = await GetAsBrowser(visitor, path);

            var html = await page.Content.ReadAsStringAsync(TestContext.CancellationToken);

            Assert.Contains("<main", html, $"{path} wasn't pre-rendered.");
            Assert.DoesNotContain("<blazor-ssr", html, StringComparison.OrdinalIgnoreCase, $"{path} is streamed, so the stored copy every later visitor gets is half of it.");

            Assert.IsNotNull(page.Headers.CacheControl, $"{path} isn't offered to the CDN.");
            Assert.IsTrue(page.Headers.CacheControl.Public && page.Headers.CacheControl.SharedMaxAge > TimeSpan.Zero, $"{path} isn't offered to the CDN: {page.Headers.CacheControl}");
            Assert.IsFalse(page.Headers.Contains("Set-Cookie"),
                $"{path}, offered to the CDN, carries a cookie, so the CDN keeps none of the site's pages: {string.Join(", ", page.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [])}");
        }
    }

    private async Task<HttpResponseMessage> GetAsBrowser(HttpClient httpClient, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);

        var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        return response;
    }
}
