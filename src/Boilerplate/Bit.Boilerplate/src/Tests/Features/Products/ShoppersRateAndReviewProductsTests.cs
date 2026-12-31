//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Shared.Features.Products;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class ShoppersRateAndReviewProductsTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// Anybody may rate a product, and each counts once: rating again from the same device changes the stars, and so does
    /// rating after signing in, from that device or another one.
    /// </summary>
    [TestMethod]
    public async Task AShopperCountsOnceInAProductsRating()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var shortId = await AddProduct(server);

        await using var visitor = server.CreateAppClient();
        await using var shopper = server.CreateAppClient();

        var store = visitor.GetController<IProductViewController>();
        var (visitorsDevice, shoppersDevice) = (Guid.NewGuid(), Guid.NewGuid());

        await AssertRatings(store, shortId, [0, 0, 0, 0, 0]);

        await store.Rate(shortId, new() { Stars = 2, VisitorId = visitorsDevice }, cancellationToken);
        var rated = await store.Rate(shortId, new() { Stars = 4, VisitorId = visitorsDevice }, cancellationToken);
        Assert.AreEqual(4, rated.AverageRating, "The page isn't told what the product's rating is with the shopper's stars in it.");
        await AssertRatings(store, shortId, [0, 0, 0, 1, 0]);

        await store.Rate(shortId, new() { Stars = 1, VisitorId = shoppersDevice }, cancellationToken);
        await AssertRatings(store, shortId, [1, 0, 0, 1, 0]);

        // The second one signs in, on the device they rated from and on another.
        await TestAccountUtils.CreateAndSignIn(shopper, cancellationToken);
        var signedInStore = shopper.GetController<IProductViewController>();

        await signedInStore.Rate(shortId, new() { Stars = 5, VisitorId = shoppersDevice }, cancellationToken);
        await AssertRatings(store, shortId, [0, 0, 0, 1, 1]);

        await signedInStore.Rate(shortId, new() { Stars = 3, VisitorId = Guid.NewGuid() }, cancellationToken);
        await AssertRatings(store, shortId, [0, 0, 1, 1, 0]);

        foreach (var stars in new[] { 0, 6 })
        {
            await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => store.Rate(shortId, new() { Stars = stars, VisitorId = visitorsDevice }, cancellationToken), $"A product takes {stars} stars.");
        }

        await AssertRatings(store, shortId, [0, 0, 1, 1, 0]);
    }

    /// <summary>
    /// A review takes signing in, and nobody else reads it before the store approves it. Another one from the same shopper
    /// takes the first one's place and waits again, so what an admin approved is what shoppers read. It counts as their
    /// stars too, and its author's email never shows.
    /// </summary>
    [TestMethod]
    public async Task AReviewShowsOnlyOnceTheStoreApprovesIt()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var shortId = await AddProduct(server);

        await using var visitor = server.CreateAppClient();
        await using var shopper = server.CreateAppClient();
        var store = visitor.GetController<IProductViewController>();
        var device = Guid.NewGuid();

        await Assert.ThrowsExactlyAsync<UnauthorizedException>(() => store.AddReview(shortId, device, new() { Rating = 5, Text = "Anonymous" }, cancellationToken), "Somebody who isn't signed in writes a review.");

        await TestAccountUtils.CreateAndSignIn(shopper, cancellationToken);
        var signedInStore = shopper.GetController<IProductViewController>();

        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => signedInStore.AddReview(shortId, device, new() { Rating = 5 }, cancellationToken), "A review says nothing.");

        await signedInStore.AddReview(shortId, device, new() { Rating = 5, Text = "The first one", Status = ProductReviewStatus.Approved }, cancellationToken);

        Assert.IsEmpty((await store.GetReviews(shortId, cancellationToken)).Items, "A review shows before the store approves it.");
        await AssertRatings(store, shortId, [0, 0, 0, 0, 1]);

        await ApproveReviews(server, shortId);

        var shown = (await store.GetReviews(shortId, cancellationToken)).Items.Single();
        Assert.AreEqual("The first one", shown.Text);
        Assert.IsNull(shown.AuthorName, "A shopper who gave no name is shown by something else of theirs.");
        Assert.AreEqual(1, (await store.Get(shortId, cancellationToken)).ReviewsCount);

        await signedInStore.AddReview(shortId, device, new() { Rating = 2, Text = "The second one" }, cancellationToken);

        Assert.IsEmpty((await store.GetReviews(shortId, cancellationToken)).Items, "A review changed after its approval shows unread by the store.");
        Assert.AreEqual(0, (await store.Get(shortId, cancellationToken)).ReviewsCount);
        await AssertRatings(store, shortId, [0, 1, 0, 0, 0]);

        await ApproveReviews(server, shortId);
        Assert.AreEqual("The second one", (await store.GetReviews(shortId, cancellationToken)).Items.Single().Text, "A shopper's two reviews both show.");
    }

    /// <summary>A product the store hasn't published isn't in the store at all: not by its address, in a list, by its reviews or to rate.</summary>
    [TestMethod]
    public async Task AnUnpublishedProductIsNowhereInTheStore()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var categoryName = $"Hidden {Guid.NewGuid():N}"[..20];
        var shortId = await AddProduct(server, isPublished: false, categoryName);

        await using var visitor = server.CreateAppClient();
        var store = visitor.GetController<IProductViewController>();

        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => store.Get(shortId, cancellationToken));
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => store.Rate(shortId, new() { Stars = 5, VisitorId = Guid.NewGuid() }, cancellationToken));
        Assert.IsEmpty(await store.WithQuery(new ODataQuery { Filter = $"{nameof(ProductDto.ShortId)} eq {shortId}" }).Get(cancellationToken));
        Assert.DoesNotContain(category => category.Name == categoryName, await store.GetCategories(cancellationToken), "A category with nothing to show is offered to shop by.");

        await ApproveReviews(server, shortId);
        Assert.IsEmpty((await store.GetReviews(shortId, cancellationToken)).Items);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Products.IgnoreQueryFilters().Where(p => p.ShortId == shortId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(p => p.IsPublished, true), cancellationToken);

        Assert.AreEqual(shortId, (await store.Get(shortId, cancellationToken)).ShortId, "Published, it still isn't in the store, so the checks above prove nothing.");
        Assert.HasCount(1, (await store.GetReviews(shortId, cancellationToken)).Items);
        Assert.Contains(category => category.Name == categoryName && category.ProductsCount is 1, await store.GetCategories(cancellationToken));
    }

    private async Task AssertRatings(IProductViewController store, int shortId, int[] counts)
    {
        var product = await store.Get(shortId, TestContext.CancellationToken);

        Assert.AreSequenceEqual(counts, product.RatingCounts, $"From one star to five, the ratings are [{string.Join(", ", product.RatingCounts)}].");
        Assert.AreEqual(counts.Sum(), product.RatingsCount);

        if (counts.Sum() is 0)
        {
            Assert.IsNull(product.AverageRating, "A product nobody rated has a rating.");
        }
        else
        {
            Assert.AreEqual(counts.Select((count, index) => count * (index + 1d)).Sum() / counts.Sum(), product.AverageRating!.Value, delta: 0.001);
        }
    }

    /// <summary>A product of the test's own with one review waiting, when it has a category of its own too.</summary>
    private async Task<int> AddProduct(AppTestServer server, bool isPublished = true, string? categoryName = null)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var category = categoryName is null
            ? await dbContext.Categories.IgnoreQueryFilters()
                //#if (multitenant == true)
                .Where(c => c.TenantId == TenantConfiguration.FallbackTenantId)
                //#endif
                .OrderBy(c => c.Name)
                .FirstAsync(cancellationToken)
            : new()
            {
                Id = Guid.NewGuid(),
                Name = categoryName,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            };

        var product = new Product
        {
            Id = Guid.NewGuid(),
            ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
            Name = $"Rated {Guid.NewGuid():N}"[..20],
            Price = 20,
            IsPublished = isPublished,
            Category = category,
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        await dbContext.Products.AddAsync(product, cancellationToken);

        if (categoryName is not null)
        {
            await dbContext.ProductReviews.AddAsync(new()
            {
                Product = product,
                Rating = 5,
                Text = "Waiting",
                CreatedOn = DateTimeOffset.UtcNow,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        return product.ShortId;
    }

    /// <summary>A store's page asks for a few reviews; a request that names no number doesn't read them all.</summary>
    [TestMethod]
    public async Task AProductsReviews_Should_ComeAPageAtATime()
    {
        const int reviews = 101;

        await using var server = new AppTestServer();
        await server.Build().Start(TestContext.CancellationToken);

        var shortId = await AddProduct(server);

        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var productId = await dbContext.Products.IgnoreQueryFilters().Where(product => product.ShortId == shortId).Select(product => product.Id).SingleAsync(TestContext.CancellationToken);

            await dbContext.ProductReviews.AddRangeAsync(Enumerable.Range(0, reviews).Select(index => new ProductReview
            {
                ProductId = productId,
                Rating = 5,
                Text = $"Review {index}",
                Status = ProductReviewStatus.Approved,
                CreatedOn = DateTimeOffset.UtcNow,
                //#if (multitenant == true)
                TenantId = TenantConfiguration.FallbackTenantId
                //#endif
            }), TestContext.CancellationToken);
            await dbContext.SaveChangesAsync(TestContext.CancellationToken);
        }

        await using var visitor = server.CreateAppClient();

        var page = await visitor.GetController<IProductViewController>().GetReviews(shortId, TestContext.CancellationToken);

        Assert.AreEqual(reviews, page.TotalCount);
        Assert.HasCount(100, page.Items);
    }

    /// <summary>Straight to the database: the Admin module, where an admin approves them, may not be in the project.</summary>
    private async Task ApproveReviews(AppTestServer server, int shortId)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // Read first: MySQL's provider writes an update that joins another table in a syntax MySQL refuses.
        var productId = await dbContext.Products.IgnoreQueryFilters().Where(product => product.ShortId == shortId).Select(product => product.Id).SingleAsync(TestContext.CancellationToken);

        var approved = await dbContext.ProductReviews.IgnoreQueryFilters()
            .Where(review => review.ProductId == productId)
            .ExecuteUpdateAsync(setters => setters.SetProperty(review => review.Status, ProductReviewStatus.Approved), TestContext.CancellationToken);

        Assert.AreEqual(1, approved, "The product doesn't have one review.");
    }
}
