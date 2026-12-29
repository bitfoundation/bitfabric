//+:cnd:noEmit
using Microsoft.AspNetCore.Http;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Server.Api.Features.Caching;
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.TemplateServer)]
public partial class ProductResponseCacheTests
{
    // Seeded members of the default (fallback) store tenant. See UserConfiguration and TenantMembershipConfiguration.
    private const string TenantAdminEmail = "willow-admin@bitfabric.co";
    private const string TenantUserEmail = "willow-user@bitfabric.co";
    private const string Password = "12345678";

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Proves that with <c>ResponseCaching:EnableOutputCaching</c> and <c>WebAppRender:PrerenderEnabled</c> both on, the
    /// product's <c>UserAgnostic</c> API response and its pre-rendered public page really are stored in ASP.NET Core's
    /// output cache, that a write through the app reaches them once its cache is invalidated, and that nothing else does.
    /// <list type="number">
    /// <item>A product is inserted straight into the database for the default fallback tenant, then read as the
    /// signed-in tenant-user through <c>ProductViewController.Get</c> (which is <c>UserAgnostic</c>, so it is cached
    /// even for an authenticated caller, keyed by her tenant - See <c>AppResponseCachePolicy</c>), and anonymously as
    /// the pre-rendered <c>/product/{shortId}</c> page - the latter under both culture prefixes and with a query string,
    /// each of which lands in the output cache as an entry of its own. All of them are now in the output cache.</item>
    /// <item>The tenant-admin - the member holding <c>ProductCatalog_Manage</c> for that tenant - edits the description
    /// through the real <c>ProductController.Update</c> endpoint, which leaves the purge to <c>CachePurgeJobRunner</c>, so
    /// every reader still sees the old one. Then she presses Invalidate cache, and all of them see the new one at once,
    /// which proves the tags <c>AppResponseCachePolicy</c> writes match those of <c>ProductCache.CreateTags</c> - and,
    /// since a tag names the product alone, that the culture and query string an entry was cached under are no part of it.</item>
    /// <item>The product is then deleted straight from the database, bypassing the app and therefore the purge. Both
    /// readers keep seeing the deleted product, which is the definitive proof that their responses are being served from
    /// the output cache rather than re-read from the database.</item>
    /// <item>Finally the cache is purged again and the very same reads now report the product as gone, which rules out
    /// any explanation for step 3 other than the cache.</item>
    /// </list>
    /// Note: this test needs both <c>ProductController</c> (Admin module) and <c>ProductViewController</c> / the product
    /// page (Sales module), and <c>module</c> is a single-choice template parameter, so no generated project can host it.
    /// So it lives in Boilerplate.Tests.Internal, which never ships, and only ever runs against the template's own source tree.
    /// </summary>
    [TestMethod]
    public async Task OutputCache_Should_ServeProduct_UntilItsCacheIsPurged()
    {
        await using var server = new AppTestServer();

        await server.Build(
            configureTestServices: services => services.FakeExternalStatistics(),
            configureTestConfiguration: configuration =>
            {
                // Pre-rendering makes the server produce the product page's HTML itself, so the page is a cacheable
                // response rather than an empty shell filled in later by the client.
                configuration["WebAppRender:PrerenderEnabled"] = "true";
                configuration["ResponseCaching:EnableOutputCaching"] = "true";
            }).Start(TestContext.CancellationToken);

        // A marker keeps the assertions immune to anything else the page happens to render, and keeps this test's rows
        // isolated from the other tests sharing the same database.
        var marker = Guid.NewGuid().ToString("N");
        var productName = $"cached-product-{marker}";
        var originalDescription = $"original-description-{marker}";
        var updatedDescription = $"updated-description-{marker}";

        var (productId, productShortId) = await CreateProduct(server, productName, originalDescription);

        try
        {

            // ---- Step 1: both readers fetch the product, filling the output cache ----

            // The signed-in tenant-user reads it through the public (UserAgnostic) product view API.
            await using var tenantUserClient = server.CreateAppClient();
            await SignIn(tenantUserClient, TenantUserEmail);
            var tenantUserProductView = tenantUserClient.GetController<IProductViewController>();

            var seenByTenantUser = await tenantUserProductView.Get(productShortId, TestContext.CancellationToken);
            Assert.AreEqual(productName, seenByTenantUser.Name);
            Assert.AreEqual(originalDescription, seenByTenantUser.DescriptionText);

            // ...and an anonymous visitor reads the pre-rendered public product page. A bare HttpClient - rather than the
            // app's - keeps this reader free of any access token and of the client-side message handlers
            // (retry, client caching, exception translation) that would sit between the assertions and what the server
            // actually returned.
            using var visitorHttpClient = new HttpClient { BaseAddress = server.WebAppAddress };

            // The same page, requested four ways. The bare url no longer has an entry of its own - UseCultureUrlRedirection
            // 302s it onto its culture-prefixed form, so requesting it exercises the redirect and lands on the en-US entry -
            // while the rest each get their own: the (culture-prefixed) path is part of the key, the entry varies by
            // culture, and QueryKeys = "*" gives every query string its own entry. They all carry the one tag
            // AppResponseCachePolicy derives from the bare, culture-less path. So the single purge that the admin's edit
            // triggers in step 2 has to clear all of them at once.
            string[] pageUrls =
            [
                $"{PageUrls.Product}/{productShortId}",
                $"/en-US{PageUrls.Product}/{productShortId}",
                $"/fa-IR{PageUrls.Product}/{productShortId}",
                $"{PageUrls.Product}/{productShortId}?utm_source={marker}"
            ];

            foreach (var pageUrl in pageUrls)
            {
                var html = await GetProductPage(visitorHttpClient, pageUrl, assertOutputCachingIsActive: true);
                Assert.Contains(productName, html, $"'{pageUrl}' should render the product.");
                Assert.Contains(originalDescription, html, $"'{pageUrl}' should render the product.");
            }

            // ---- Step 2: the tenant-admin edits the description through the real write endpoint ----

            await using (var tenantAdminClient = server.CreateAppClient())
            {
                var tenantAdminUser = await SignIn(tenantAdminClient, TenantAdminEmail);

                // ProductController demands a privileged session, a selected tenant and ProductCatalog_Manage. Her fresh
                // password sign-in covers the first, and being a t-admin of the tenant that owns the product covers the rest.
                Assert.AreEqual(TenantConfiguration.FallbackTenantId, tenantAdminUser.GetTenantId());
                Assert.IsTrue(tenantAdminUser.HasFeature(AppFeatures.AdminPanel.ProductCatalog_Manage));

                var products = tenantAdminClient.GetController<IProductController>();

                var toUpdate = await products.Get(productId, TestContext.CancellationToken);
                toUpdate.DescriptionText = updatedDescription;
                toUpdate.DescriptionHTML = $"<p>{updatedDescription}</p>";

                var updated = await products.Update(toUpdate, TestContext.CancellationToken);
                Assert.AreEqual(updatedDescription, updated.DescriptionText);

                Assert.AreEqual(originalDescription, (await tenantUserProductView.Get(productShortId, TestContext.CancellationToken)).DescriptionText,
                    "The save itself purged the product, which costs a request to the CDN for every change.");

                await products.InvalidateCache(productId, TestContext.CancellationToken);
            }

            // For the page this also means the one purge reached every culture and every query string variant of it.
            var seenAfterPurge = await tenantUserProductView.Get(productShortId, TestContext.CancellationToken);
            Assert.AreEqual(updatedDescription, seenAfterPurge.DescriptionText);

            foreach (var pageUrl in pageUrls)
            {
                var html = await GetProductPage(visitorHttpClient, pageUrl);
                Assert.Contains(updatedDescription, html, $"'{pageUrl}' should have been purged by Invalidate cache.");
                Assert.DoesNotContain(originalDescription, html, $"'{pageUrl}' should have been purged by Invalidate cache.");
            }

            // ---- Step 3: the product is deleted behind the app's back, so nothing purges its cache ----

            await DeleteProduct(server, productId);

            await using (var scopeApiApp = server.ApiApp.Services.CreateAsyncScope())
            {
                var dbContext = scopeApiApp.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.IsFalse(await dbContext.Products.IgnoreQueryFilters().AnyAsync(p => p.Id == productId, TestContext.CancellationToken),
                    "The product should be gone from the database at this point.");
            }

            // Nothing evicted the cached responses, so both readers keep being served the deleted product. Reaching the
            // database would have produced a ResourceNotFoundException (API) and a not-found page (pre-rendered page).
            var seenAfterDelete = await tenantUserProductView.Get(productShortId, TestContext.CancellationToken);
            Assert.AreEqual(productName, seenAfterDelete.Name);
            Assert.AreEqual(updatedDescription, seenAfterDelete.DescriptionText);

            foreach (var pageUrl in pageUrls)
            {
                var html = await GetProductPage(visitorHttpClient, pageUrl);
                Assert.Contains(productName, html, $"'{pageUrl}' should still be served from the cache.");
                Assert.Contains(updatedDescription, html, $"'{pageUrl}' should still be served from the cache.");
            }

            // ---- Step 4: purging makes the deletion visible, which rules out anything but the cache in step 3 ----

            // The row is gone, so ProductController.InvalidateCache would answer 404; this control step purges directly.
            await using (var scopeApiApp = server.ApiApp.Services.CreateAsyncScope())
            {
                await PurgeProductCache(scopeApiApp, productShortId);
            }

            await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(
                () => tenantUserProductView.Get(productShortId, TestContext.CancellationToken));

            foreach (var pageUrl in pageUrls)
            {
                var html = await GetProductPage(visitorHttpClient, pageUrl);
                Assert.DoesNotContain(productName, html, $"'{pageUrl}' should have been purged.");
            }
        }
        finally
        {
            // Step 3 already removed it on the happy path; this is what keeps a run that fails anywhere above from
            // leaving a product behind in the database this suite shares with the developer's own app. An
            // ExecuteDeleteAsync of an already deleted row affects zero rows, and the server is disposed after this.
            await DeleteProduct(server, productId);
        }
    }

    /// <summary>
    /// The Product schema search engines build a product's rich result from. ProductPage writes it in a HeadContent of
    /// its own, beside AppPageData's, and a page has one HeadOutlet, where only the last HeadContent rendered is shown.
    /// </summary>
    [TestMethod]
    public async Task PrerenderedProductPage_Should_CarryTheProductSchema()
    {
        await using var server = new AppTestServer();

        await server.Build(
            configureTestServices: services => services.FakeExternalStatistics(),
            configureTestConfiguration: configuration => configuration["WebAppRender:PrerenderEnabled"] = "true")
            .Start(TestContext.CancellationToken);

        var marker = Guid.NewGuid().ToString("N");
        var productName = $"head-product-{marker}";
        var (productId, productShortId) = await CreateProduct(server, productName, $"description-{marker}");

        try
        {
            using var visitorHttpClient = new HttpClient { BaseAddress = server.WebAppAddress };

            var html = await GetProductPage(visitorHttpClient, $"/en-US{PageUrls.Product}/{productShortId}");

            // The renderer html-encodes attribute values, so the "+" arrives as &#x2B; - a browser reads it back as "+".
            var hasProductSchema = html.Contains("type=\"application/ld+json\"") || html.Contains("type=\"application/ld&#x2B;json\"");
            Assert.IsTrue(hasProductSchema, "The Product schema is emitted by ProductPage's head fragment.");
            Assert.Contains($"\"name\":\"{productName}\"", html, "The Product schema names the product.");
        }
        finally
        {
            await DeleteProduct(server, productId);
        }
    }

    /// <summary>
    /// The purge after creating or deleting a product must evict <c>products.xml</c> and the collection it is rebuilt from -
    /// <c>UseSiteMap</c> re-reads that collection through the same caches, so purging the document alone would write
    /// the stale catalogue straight back. <c>sitemap.xml</c> is not part of this: it lists pages, never products.
    /// </summary>
    [TestMethod]
    public async Task OutputCache_Should_PurgeTheProductsSiteMap_WhenTheCatalogChanges()
    {
        await using var server = new AppTestServer();

        var replays = new ReplayCountingOutputCacheStore.Counter();

        await server.Build(
            configureTestServices: services => services.FakeExternalStatistics(),
            // products.xml is Server.Web's, and so is the output cache that replays it.
            configureTestWebAppServices: services => services.CountOutputCacheReplays(replays),
            configureTestConfiguration: configuration => configuration["ResponseCaching:EnableOutputCaching"] = "true")
            .Start(TestContext.CancellationToken);

        using var visitorHttpClient = new HttpClient { BaseAddress = server.WebAppAddress };

        // Both fetches happen before the product exists, so the entry the assertions below have to defeat is in place:
        // whatever the second one returned is what a cache would keep replaying.
        var warmUp = await GetProductsSiteMap(visitorHttpClient, assertOutputCachingIsActive: true);
        var cachedBeforeTheCreate = await GetProductsSiteMap(visitorHttpClient);
        Assert.AreEqual(warmUp, cachedBeforeTheCreate,
            "products.xml is not being replayed from the output cache, so this test cannot tell a purge from a natural miss.");

        // Equal bodies prove nothing on their own: products.xml is deterministic, so two live reads match too. The
        // store having actually answered one of them is what makes every assertion below non-vacuous.
        Assert.IsGreaterThan(0, replays.Count,
            "The output cache never replayed a stored entry, so a purge and a plain cache miss are indistinguishable here.");

        var marker = Guid.NewGuid().ToString("N");
        ProductDto? created = null;

        try
        {
            await using var client = server.CreateAppClient();
            await SignIn(client, TenantAdminEmail);
            var products = client.GetController<IProductController>();

            // IgnoreQueryFilters because a bare DI scope has no HttpContext for TenantProvider to read the tenant from.
            await using var scopeApiApp = server.ApiApp.Services.CreateAsyncScope();
            var dbContext = scopeApiApp.ServiceProvider.GetRequiredService<AppDbContext>();
            var categoryId = await dbContext.Products
                .IgnoreQueryFilters()
                .Where(p => p.TenantId == TenantConfiguration.FallbackTenantId)
                .Select(p => p.CategoryId)
                .FirstAsync(TestContext.CancellationToken);

            // A real authenticated POST, so the purge under test is the one ProductController.Create leaves to the job.
            created = await products.Create(new()
            {
                Name = $"sitemap-product-{marker}",
                Price = 12_345M,
                CategoryId = categoryId,
                DescriptionText = $"description-{marker}"
            }, TestContext.CancellationToken);

            // Delimited by the closing angle bracket of <loc>, so a product whose ShortId merely starts with these
            // digits cannot satisfy it.
            var productUrl = $"{PageUrls.Product}/{created.ShortId}<";

            Assert.DoesNotContain(productUrl, cachedBeforeTheCreate, "The cached document predates the product.");

            await PurgeWhatChanged(server);

            var afterTheCreate = await GetProductsSiteMap(visitorHttpClient);
            Assert.Contains(productUrl, afterTheCreate,
                "products.xml still advertises the catalogue as it was before the product was created.");

            // And the other direction: a delete has to take the url back out, or the sitemap keeps sending crawlers to a 404.
            var toDelete = await products.Get(created.Id, TestContext.CancellationToken);
            await products.Delete(created.Id, toDelete.Version, TestContext.CancellationToken);
            var deletedProduct = created;
            created = null;

            await PurgeWhatChanged(server);

            var afterTheDelete = await GetProductsSiteMap(visitorHttpClient);
            Assert.DoesNotContain(productUrl, afterTheDelete,
                $"products.xml still lists the deleted product '{deletedProduct.ShortId}', whose page now answers 404.");
        }
        finally
        {
            if (created is not null)
                await DeleteProduct(server, created.Id);
        }
    }

    /// <summary>The run of <c>CachePurgeJobRunner</c> that comes every 5 minutes.</summary>
    private async Task PurgeWhatChanged(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<CachePurgeJobRunner>().PurgePending(TestContext.CancellationToken);
    }

    private async Task<string> GetProductsSiteMap(HttpClient httpClient, bool assertOutputCachingIsActive = false)
    {
        using var response = await httpClient.GetAsync("/products.xml", TestContext.CancellationToken);
        response.EnsureSuccessStatusCode();

        if (assertOutputCachingIsActive)
        {
            Assert.IsTrue(response.Headers.TryGetValues("App-Cache-Response", out var appCacheResponse));
            Assert.DoesNotContain("Output:-1", string.Concat(appCacheResponse!),
                "Output caching should be active for products.xml, or there is no stale entry for the purge to clear.");
        }

        return await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
    }

    /// <summary>
    /// Inserts a product for the default fallback tenant. <c>IgnoreQueryFilters</c> is required for the reads because
    /// this bare DB scope has no HttpContext, so the tenant-aware row level security query filter has no current tenant
    /// to resolve and would otherwise throw (See <c>TenantProvider.GetCurrentTenantId</c>). The insert assigns the
    /// tenant explicitly for the same reason (See <c>AppDbContext.OnSavingChanges</c>).
    /// </summary>
    private async Task<(Guid Id, int ShortId)> CreateProduct(AppTestServer server, string name, string description)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var categoryId = await dbContext.Products
            .IgnoreQueryFilters()
            .Where(p => p.TenantId == TenantConfiguration.FallbackTenantId)
            .Select(p => p.CategoryId)
            .FirstAsync(TestContext.CancellationToken);

        var product = new Product
        {
            Id = Guid.NewGuid(),
            // ShortId is unique across the whole table and the seed already occupies a low range, so stay well above it
            // to survive other tests inserting their own products in parallel.
            ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
            Name = name,
            Price = 12_345M,
            CategoryId = categoryId,
            CreatedOn = DateTimeOffset.UtcNow,
            DescriptionText = description,
            DescriptionHTML = $"<p>{description}</p>",
            TenantId = TenantConfiguration.FallbackTenantId
        };

        await dbContext.Products.AddAsync(product, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return (product.Id, product.ShortId);
    }

    private async Task DeleteProduct(AppTestServer server, Guid productId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await dbContext.Products
            .IgnoreQueryFilters()
            .Where(p => p.Id == productId)
            .ExecuteDeleteAsync(TestContext.CancellationToken);
    }

    /// <summary>
    /// Signs the given e-mail in on <paramref name="client"/> and returns her resulting claims. The access token
    /// lands in that client's (in-memory) TestStorageService, so every controller created from the same client calls
    /// the server as her.
    /// </summary>
    private async Task<ClaimsPrincipal> SignIn(AppClient client, string email)
    {
        var authManager = client.AuthManager;

        var requiresTwoFactor = await authManager.SignIn(new()
        {
            Email = email,
            Password = Password
        }, TestContext.CancellationToken);

        Assert.IsFalse(requiresTwoFactor, $"'{email}' is not expected to have two factor authentication enabled.");

        return (await authManager.GetAuthenticationStateAsync()).User;
    }

    /// <summary>
    /// Purges what shows the product, which needs an HttpContext of its own to decide whether the request came through a
    /// CDN, and there is none in a bare DI scope (See <c>ResponseCacheService.PurgeCache</c>).
    /// </summary>
    private async Task PurgeProductCache(AsyncServiceScope scopeApiApp, int productShortId)
    {
        var httpContextAccessor = scopeApiApp.ServiceProvider.GetRequiredService<IHttpContextAccessor>();
        httpContextAccessor.HttpContext ??= new DefaultHttpContext { RequestServices = scopeApiApp.ServiceProvider };

        var responseCacheService = scopeApiApp.ServiceProvider.GetRequiredService<ResponseCacheService>();

        await responseCacheService.PurgeCacheTags(ProductCache.CreateTags([productShortId]));
    }

    /// <summary>
    /// Fetches the pre-rendered public product page. A bare HttpClient is used rather than Playwright so that what gets
    /// asserted is the exact HTML the server produced (or replayed from the output cache), with no client-side
    /// re-rendering on top of it.
    /// </summary>
    private async Task<string> GetProductPage(HttpClient httpClient, string pageUrl, bool assertOutputCachingIsActive = false)
    {
        using var response = await httpClient.GetAsync(pageUrl, TestContext.CancellationToken);

        if (assertOutputCachingIsActive)
        {
            // AppResponseCachePolicy reports what it decided for this request; Output:-1 would mean the page never
            // reached the output cache, making the rest of this test meaningless.
            Assert.IsTrue(response.Headers.TryGetValues("App-Cache-Response", out var appCacheResponse));
            Assert.DoesNotContain("Output:-1", string.Concat(appCacheResponse!),
                $"Output caching should be active for the pre-rendered product page at '{pageUrl}'.");
        }

        return await response.Content.ReadAsStringAsync(TestContext.CancellationToken);
    }
}
