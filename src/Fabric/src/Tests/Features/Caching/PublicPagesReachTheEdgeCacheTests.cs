using System.Buffers.Text;
using System.Security.Cryptography;
using Bit.Fabric.LandingPage.Client.Infrastructure;
using Bit.Fabric.LandingPage.Client.Infrastructure.Api;
using Bit.Fabric.LandingPage.Client.Infrastructure.Services;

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

            await AssertAFileIsKeptOnlyAsItsOwnVersion(visitor, "_framework/bit.blazor.web.es2019.js");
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

        await AssertAFileIsKeptOnlyAsItsOwnVersion(visitor, "_framework/bit.blazor.web.es2019.js");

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

    /// <summary>
    /// A page kept for everyone carries nothing of the visitor it was made for: not their theme, not what their address asks
    /// for, not their language. The pages that read their query are kept for each.
    /// </summary>
    [TestMethod]
    public async Task AKeptPageOfTheSite_Should_CarryNothingOfItsFirstVisitor()
    {
        await using var server = new LandingTestServer(environmentName: Environments.Production);
        await server.Build().Start(TestContext.CancellationToken);

        using var visitor = new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { BaseAddress = server.Address };

        using var first = await GetAsBrowser(visitor, $"/en-US{LandingRoutes.Pricing}?utm_source=first", "bit-theme-preference=fluent2-dark; bit-theme-pair=dark");
        var html = await first.Content.ReadAsStringAsync(TestContext.CancellationToken);
        Assert.DoesNotContain("utm_source", html, "The page's links carry on what its first visitor's address asked for.");

        using var second = await GetAsBrowser(visitor, $"/en-US{LandingRoutes.Pricing}");
        Assert.IsNotNull(second.Headers.Age, "The query, which the page doesn't read, makes a second copy of it.");
        Assert.AreEqual(html, await second.Content.ReadAsStringAsync(TestContext.CancellationToken));

        using var plain = await GetAsBrowser(visitor, $"/en-US{LandingRoutes.Trust}");
        using var dark = await GetAsBrowser(visitor, $"/en-US{LandingRoutes.Cost}", "bit-theme-preference=fluent2-dark; bit-theme-pair=dark");
        Assert.AreEqual(RootTag(await plain.Content.ReadAsStringAsync(TestContext.CancellationToken)), RootTag(await dark.Content.ReadAsStringAsync(TestContext.CancellationToken)), "The page carries its first visitor's theme.");

        using var redirect = await visitor.GetAsync($"{LandingRoutes.Trust}?no-prerender", TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.Redirect, redirect.StatusCode, "An address without a language is one page for every language.");

        using var answers = await GetAsBrowser(visitor, $"/en-US{LandingRoutes.NewProject}?name=Bluebird");
        using var otherAnswers = await GetAsBrowser(visitor, $"/en-US{LandingRoutes.NewProject}?name=Redstart");
        Assert.IsNull(otherAnswers.Headers.Age, "The new project page is given with another visitor's answers.");
    }

    /// <summary>
    /// While nuget.org or the api doesn't answer, a page made without what they give isn't kept by anyone, so it is whole
    /// again as soon as they are, and neither is its text copy.
    /// </summary>
    [TestMethod]
    public async Task APageOfTheSiteWithSomethingMissing_Should_BeKeptByNoOne()
    {
        var installVersion = A.Fake<IBitCliInstallVersion>();
        var releaseNotes = A.Fake<IReleaseNotesClient>();
        A.CallTo(() => installVersion.Get(A<CancellationToken>._)).Returns((string?)null);
        A.CallTo(releaseNotes).WithReturnType<Task<ReleaseVersionDto[]>>().Throws(new HttpRequestException("The api doesn't answer."));

        await using var server = new LandingTestServer(environmentName: Environments.Production);
        await server.Build(services =>
        {
            services.Replace(ServiceDescriptor.Scoped(_ => installVersion));
            services.Replace(ServiceDescriptor.Scoped(_ => releaseNotes));
        }).Start(TestContext.CancellationToken);

        using var visitor = new HttpClient { BaseAddress = server.Address };

        foreach (var path in new[] { $"/en-US{LandingRoutes.Cli}", "/cli.txt", $"/en-US{LandingRoutes.Releases}", $"/en-US{LandingRoutes.LlmsFull}" })
        {
            for (var visit = 1; visit <= 2; visit++)
            {
                using var response = await GetAsBrowser(visitor, path);

                Assert.IsTrue(response.Headers.CacheControl is { NoStore: true }, $"{path} is offered to the CDN: {response.Headers.CacheControl}");
                Assert.IsNull(response.Headers.Age, $"{path} is kept by the server.");
            }
        }

        foreach (var path in new[] { "/releases.txt", "/llms-full.txt" })
        {
            using var response = await visitor.GetAsync(path, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode, $"{path} is made of a page with something missing.");
        }
    }

    private static string RootTag(string html) => Regex.Match(html, "<html[^>]*>").Value;

    /// <summary>
    /// While a deployment's old and new servers both answer, a page of one can ask the other for a file. Kept for a week
    /// under the other version's address, that file would outlive the deployment.
    /// </summary>
    private async Task AssertAFileIsKeptOnlyAsItsOwnVersion(HttpClient visitor, string file)
    {
        using var content = await GetAsBrowser(visitor, file);
        var version = Base64Url.EncodeToString(SHA256.HashData(await content.Content.ReadAsByteArrayAsync(TestContext.CancellationToken)));

        using var own = await GetAsBrowser(visitor, $"{file}?v=sha256-{version}");
        Assert.AreEqual(TimeSpan.FromDays(7), own.Headers.CacheControl!.MaxAge);

        using var other = await GetAsBrowser(visitor, $"{file}?v=sha256-{new string('A', version.Length)}");
        Assert.AreEqual(HttpStatusCode.OK, other.StatusCode);
        Assert.IsTrue(other.Headers.CacheControl is { NoCache: true, MaxAge: null }, other.Headers.CacheControl?.ToString());
    }

    private async Task<HttpResponseMessage> GetAsBrowser(HttpClient httpClient, string path, string? cookies = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
        if (cookies is not null)
        {
            request.Headers.Add("Cookie", cookies);
        }

        var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        return response;
    }
}
