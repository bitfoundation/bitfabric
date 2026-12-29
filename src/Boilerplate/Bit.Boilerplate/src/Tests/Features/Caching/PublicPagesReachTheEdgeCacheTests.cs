//+:cnd:noEmit
using System.Buffers.Text;
using System.Security.Cryptography;
//#if (module == "Sales")
using Boilerplate.Client.Core.Components.Pages.Home;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

//#endif
namespace Boilerplate.Tests.Features.Caching;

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

            // Read as it arrives: a client that waits for a streamed response to finish can't tell it was streamed.
            using (var page = await GetAsBrowser(visitor, PageUrls.Home))
            {
                var html = await page.Content.ReadAsStringAsync(TestContext.CancellationToken);

                //#if (module == "Sales")
                Assert.Contains(AppStrings.ResourceManager.GetString(nameof(AppStrings.StoreHeroMessage), CultureInfo.InvariantCulture)!, html);
                //#else
                Assert.Contains(AppStrings.ResourceManager.GetString(nameof(AppStrings.HomeMessage), CultureInfo.InvariantCulture)!, html);
                //#endif
                Assert.DoesNotContain("<blazor-ssr", html, StringComparison.OrdinalIgnoreCase, "A streamed page is stored, and every later visitor gets half of it.");

                if (CultureInfoManager.InvariantGlobalization is false)
                {
                    // Only a culture-prefixed address is one page for everyone, which is what makes it the CDN's to keep.
                    Assert.IsNotNull(page.Headers.CacheControl, "A public page isn't offered to the CDN.");
                    Assert.IsTrue(page.Headers.CacheControl.Public && page.Headers.CacheControl.SharedMaxAge > TimeSpan.Zero, $"A public page isn't offered to the CDN: {page.Headers.CacheControl}");

                    Assert.IsFalse(page.Headers.Contains("Set-Cookie"),
                        $"A page offered to the CDN carries a cookie, so the CDN keeps none of the site's pages: {string.Join(", ", page.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : [])}");
                }
            }

            //#if (module == "Sales")
            await AssertTheStoresAddressesAreCachedApart(server, visitor);

            //#endif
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
            using var page = await GetAsBrowser(visitor, PageUrls.Home);

            Assert.IsTrue(page.Headers.TryGetValues("Set-Cookie", out var cookies), "A page no shared cache keeps no longer remembers the visitor's language.");
            Assert.Contains(cookie => cookie.StartsWith(CultureService.CultureCookieName, StringComparison.Ordinal), cookies, "A page no shared cache keeps no longer remembers the visitor's language.");
        }
    }

    //#if (module == "Sales")
    /// <summary>
    /// The home page keeps the category and the search in its address, and the cache keeps a page for each address: the
    /// whole store's page, stored first, never answers for a category or a search, nor theirs for it, and each is
    /// rendered on the server with its own products.
    /// </summary>
    private async Task AssertTheStoresAddressesAreCachedApart(AppTestServer server, HttpClient visitor)
    {
        (Guid Id, string Name) category;

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var categories = scope.ServiceProvider.GetRequiredService<AppDbContext>().Categories.IgnoreQueryFilters();
            //#if (multitenant == true)
            categories = categories.Where(c => c.TenantId == TenantConfiguration.FallbackTenantId);
            //#endif
            var last = await categories.Where(c => c.Products.Any(p => p.IsPublished)).OrderByDescending(c => c.Name).Select(c => new { c.Id, c.Name }).FirstAsync(TestContext.CancellationToken);
            category = (last.Id, last.Name!);
        }

        foreach (var (path, title) in new[]
        {
            (PageUrls.Home, Text(nameof(AppStrings.StoreAllProducts))),
            ($"{PageUrls.Home}?{HomePage.CategoryQueryKey}={category.Id}", category.Name),
            ($"{PageUrls.Home}?{HomePage.SearchQueryKey}={Uri.EscapeDataString(category.Name)}", string.Format(Text(nameof(AppStrings.StoreSearchResults)), category.Name)),
            (PageUrls.Home, Text(nameof(AppStrings.StoreAllProducts)))
        })
        {
            using var page = await GetAsBrowser(visitor, path);
            var html = WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync(TestContext.CancellationToken));
            var shown = Regex.Match(html, """<h2[^>]*id="products-section-title"[^>]*>(?<title>[^<]*)<""").Groups["title"].Value.Trim();

            Assert.AreEqual(title, shown, $"{path} is answered with another address's products.");
        }

        static string Text(string key) => AppStrings.ResourceManager.GetString(key, CultureInfo.InvariantCulture)!;
    }

    //#endif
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

    private async Task<HttpResponseMessage> GetAsBrowser(HttpClient httpClient, string path)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);

        var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        return response;
    }
}
