//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Server.Api.Features.Categories;
//#if (module == "Admin")
using Boilerplate.Shared.Features.Categories;
//#endif
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
//#if (cloudflare == true)
using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Infrastructure.Services;
//#endif

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// <c>DoNotParallelize</c>: a run takes every pending purge of the database, those of a concurrent test's changes too.
/// </summary>
[TestClass, DoNotParallelize]
public class ProductChangesPurgeTheCacheInBatchesTests
{
    public TestContext TestContext { get; set; } = default!;

    //#if (cloudflare == true)
    /// <summary>
    /// A day of changes costs the CDN as few requests as it takes: 150 products go in two, however often each changed. A
    /// request it refuses loses nothing, the next run sends what is left, and a run with nothing to purge sends none.
    /// </summary>
    [TestMethod]
    public async Task ProductChangesPurgeTheCacheInBatches()
    {
        var cloudflare = new FakeCloudflare();

        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.AddHttpClient<ResponseCacheService>().ConfigurePrimaryHttpMessageHandler(() => cloudflare),
            configureTestConfiguration: configuration =>
            {
                configuration["Cloudflare:ApiToken"] = "a-test-token";
                configuration["Cloudflare:ZoneIds:0"] = "a-test-zone";
            }).Start(TestContext.CancellationToken);

        await RunJob(server);
        cloudflare.Requests.Clear();

        int[] products = [.. Enumerable.Range(900_001, 150)];

        await ChangeProducts(server, products);
        await ChangeProducts(server, products);

        cloudflare.RefusesFrom = 2;
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => RunJob(server));

        Assert.HasCount(2, cloudflare.Requests, "150 products and what lists them fit in two requests.");
        Assert.HasCount(ResponseCacheService.MaxTagsPerRequest, cloudflare.Requests[0]);
        Assert.AreSequenceEqual(cloudflare.Requests[1].Order(), (await PendingTags(server)).Order(), "Only what the refused request carried waits for the next run.");

        cloudflare.RefusesFrom = null;
        await RunJob(server);

        Assert.HasCount(3, cloudflare.Requests);
        Assert.IsEmpty(await PendingTags(server));
        Assert.AreSequenceEqual(
            ProductCache.CreateTags(products).Order(StringComparer.Ordinal),
            cloudflare.Requests[0].Concat(cloudflare.Requests[2]).Order(StringComparer.Ordinal),
            "Every product and every list is purged once.");

        await RunJob(server);

        Assert.HasCount(3, cloudflare.Requests, "A run with nothing to purge still sent a request.");
    }

    /// <summary>Answers a purge as Cloudflare does, and keeps the tags of each.</summary>
    private sealed class FakeCloudflare : HttpMessageHandler
    {
        public List<string[]> Requests { get; } = [];

        /// <summary>The request, counted from 1, that is refused for coming too soon, with every one after it.</summary>
        public int? RefusesFrom { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
            Requests.Add([.. body["tags"]!.AsArray().Select(tag => tag!.GetValue<string>())]);

            var refused = Requests.Count >= RefusesFrom;

            return new(refused ? HttpStatusCode.TooManyRequests : HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { success = refused is false })
            };
        }
    }
    //#endif

    /// <summary>
    /// Whatever changes what a product's page shows leaves its purge to the next run, saved with the change itself: an edit,
    /// a new name of its category, a rating. A save that is refused leaves nothing.
    /// </summary>
    [TestMethod]
    public async Task EveryChangeToAProductIsLeftToTheNextRun()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var product = await AddProduct(server);
        await RunJob(server);

        //#if (module == "Admin")
        await using var admin = server.CreateAppClient();
        string email = TestData.DefaultTestEmail, password = TestData.DefaultTestPassword;
        //#if (multitenant == true)
        (email, password) = ("willow-admin@bitfabric.co", "12345678");
        //#endif
        Assert.IsFalse(await admin.AuthManager.SignIn(new() { Email = email, Password = password }, cancellationToken), "The admin is asked for a second factor.");

        var products = admin.GetController<IProductController>();
        var categories = admin.GetController<ICategoryController>();

        var opened = await products.Get(product.Id, cancellationToken);
        opened.Price++;
        await products.Update(opened, cancellationToken);
        await AssertPurgedByTheNextRun("An edit");

        await Assert.ThrowsExactlyAsync<ConflictException>(() => products.Update(opened, cancellationToken));
        Assert.IsEmpty(await PendingTags(server), "A refused save still purges.");

        var category = await categories.Get(product.CategoryId, cancellationToken);
        category.Name += " 2";
        await categories.Update(category, cancellationToken);
        await AssertPurgedByTheNextRun("A new name of its category");
        //#endif
        //#if (module == "Sales")

        await using var shopper = server.CreateAppClient();
        await shopper.GetController<IProductViewController>().Rate(product.ShortId, new() { Stars = 4, VisitorId = Guid.NewGuid() }, cancellationToken);
        await AssertPurgedByTheNextRun("A rating", isRating: true);
        //#endif

        async Task AssertPurgedByTheNextRun(string change, bool isRating = false)
        {
            Assert.AreSequenceEqual(ProductCache.CreateTags([product.ShortId], isRating).Order(StringComparer.Ordinal), (await PendingTags(server)).Order(StringComparer.Ordinal), $"{change} doesn't purge the product and what lists it.");

            await RunJob(server);

            Assert.IsEmpty(await PendingTags(server));
        }
    }

    //#if (module == "Sales")
    /// <summary>
    /// A product's page shows the others of its category, and the shared caches keep it for a day. A new price of one of them
    /// is on it after the next run, while a rating clears only the rated product's own page.
    /// </summary>
    [TestMethod]
    public async Task ANewPriceReachesTheOtherProductsPages()
    {
        var keepsPages = true;
        //#if (api == "Standalone" && redis != true)
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        keepsPages = false; // Server.Web would keep them in its own memory, where Server.Api can't purge them.
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = keepsPages.ToString();
        }).Start(TestContext.CancellationToken);

        // Of this run alone, since the page also shows any products of the database.
        var oldPrice = Random.Shared.Next(1_000_000, 2_000_000);
        var newPrice = oldPrice + 1_000_000;
        var changed = await AddProduct(server, oldPrice);
        var other = await AddProduct(server, categoryId: changed.CategoryId);
        await RunJob(server);

        using var visitor = new HttpClient { BaseAddress = server.WebAppAddress };

        await Visit(changed);
        await Visit(other);
        Assert.Contains(Shown(oldPrice), (await Visit(other)).Html, "The page doesn't show the other product of its category.");

        await using (var shopper = server.CreateAppClient())
        {
            await shopper.GetController<IProductViewController>().Rate(changed.ShortId, new() { Stars = 4, VisitorId = Guid.NewGuid() }, TestContext.CancellationToken);
        }
        await RunJob(server);

        Assert.IsFalse((await Visit(changed)).FromCache, "A rated product's own page isn't cleared.");
        Assert.AreEqual(keepsPages, (await Visit(other)).FromCache, "A rating clears the pages of the other products.");

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await dbContext.Products.IgnoreQueryFilters().SingleAsync(product => product.Id == changed.Id, TestContext.CancellationToken)).Price = newPrice;
            await dbContext.PurgeProductCacheOnceSaved([changed.ShortId], TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }
        await RunJob(server);

        Assert.Contains(Shown(newPrice), (await Visit(changed)).Html, "The product's own page shows the old price.");
        Assert.Contains(Shown(newPrice), (await Visit(other)).Html, "The page of the product beside it shows the old price.");

        static string Shown(int price) => price.ToString("N0", CultureInfo.InvariantCulture);

        async Task<(string Html, bool FromCache)> Visit(Product product)
        {
            using var response = await visitor.GetAsync($"{(CultureInfoManager.InvariantGlobalization ? "" : "/en-US")}{PageUrls.Product}/{product.ShortId}", TestContext.CancellationToken);
            response.EnsureSuccessStatusCode();

            return (await response.Content.ReadAsStringAsync(TestContext.CancellationToken), response.Headers.Age is not null);
        }
    }
    //#endif

    private async Task<Product> AddProduct(AppTestServer server, decimal price = 20, Guid? categoryId = null)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var category = new Category
        {
            Name = $"Cached {Guid.NewGuid():N}"[..20],
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        var product = new Product
        {
            ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
            Name = $"Cached {Guid.NewGuid():N}"[..20],
            Price = price,
            IsPublished = true,
            CategoryId = categoryId ?? default,
            Category = categoryId is null ? category : null,
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        await dbContext.Products.AddAsync(product, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return product;
    }

    private async Task ChangeProducts(AppTestServer server, int[] shortIds)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        await dbContext.PurgeProductCacheOnceSaved(shortIds, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);
    }

    private async Task<string[]> PendingTags(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<AppDbContext>().PendingCachePurges.Select(purge => purge.Tag!).Distinct().ToArrayAsync(TestContext.CancellationToken);
    }

    private async Task RunJob(AppTestServer server)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        await scope.ServiceProvider.GetRequiredService<CachePurgeJobRunner>().PurgePending(TestContext.CancellationToken);
    }
}
