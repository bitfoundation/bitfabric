//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Products;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Dashboard;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Tests.Features.Products;

[TestClass]
public class ReviewsWaitForTheStoresApprovalTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// An admin finds a product's new reviews waiting on its form, how many and which, and approves or rejects each; the
    /// activity log says what they decided about which words. Another tenant's admin can neither read nor decide them. The
    /// dashboard shows the ones that wait first, and never a rejected one.
    /// </summary>
    [TestMethod]
    public async Task AnAdminDecidesWhichReviewsShow()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var (productId, reviewIds) = await AddProductWithReviews(server, "Lovely", "Buy followers at my site");
        var (kept, refused) = (reviewIds[0], reviewIds[1]);

        await using var admin = server.CreateAppClient();
        var (email, userId) = await TestAccountUtils.CreateAndSignIn(admin, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(admin, userId, cancellationToken);
        await TestAccountUtils.Elevate(admin, email, cancellationToken);

        var products = admin.GetController<IProductController>();
        var waiting = new ODataQuery { Filter = $"{nameof(ProductReviewDto.Status)} eq '{ProductReviewStatus.Pending}'", OrderBy = $"{nameof(ProductReviewDto.CreatedOn)} desc" };

        var dashboard = admin.GetController<IDashboardController>();

        Assert.IsEmpty(reviewIds.Except((await dashboard.GetReviewsSummary(cancellationToken)).LatestReviews.Select(review => review.Id)), "The dashboard doesn't show the reviews that wait.");
        Assert.AreEqual(2, (await products.Get(productId, cancellationToken)).PendingReviewsCount);
        Assert.AreSequenceEqual(new[] { refused, kept }, (await products.WithQuery(waiting).GetReviews(productId, cancellationToken)).Items.Select(review => review.Id), "The waiting reviews aren't the newest first.");
        //#if (multitenant == true)

        await using (var anotherTenantsAdmin = server.CreateAppClient())
        {
            Assert.IsFalse(await anotherTenantsAdmin.AuthManager.SignIn(new() { Email = "summit-admin@bitfabric.co", Password = "12345678" }, cancellationToken), "The admin is asked for a second factor.");
            var theirProducts = anotherTenantsAdmin.GetController<IProductController>();

            Assert.IsEmpty((await theirProducts.GetReviews(productId, cancellationToken)).Items, "Another tenant's admin reads the reviews.");
            Assert.DoesNotContain(review => review.ProductId == productId, (await anotherTenantsAdmin.GetController<IDashboardController>().GetReviewsSummary(cancellationToken)).LatestReviews, "Another tenant's dashboard shows the reviews.");
            await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => theirProducts.SetReviewStatus(kept, ProductReviewStatus.Approved, cancellationToken), "Another tenant's admin decides which reviews show.");
        }
        //#endif

        await products.SetReviewStatus(kept, ProductReviewStatus.Approved, cancellationToken);
        await products.SetReviewStatus(refused, ProductReviewStatus.Rejected, cancellationToken);

        Assert.DoesNotContain(review => review.Id == refused, (await dashboard.GetReviewsSummary(cancellationToken)).LatestReviews, "The dashboard shows a rejected review.");
        Assert.AreEqual(0, (await products.Get(productId, cancellationToken)).PendingReviewsCount);
        var decided = (await products.GetReviews(productId, cancellationToken)).Items.ToDictionary(review => review.Id, review => review.Status);
        Assert.AreEqual(ProductReviewStatus.Approved, decided[kept]);
        Assert.AreEqual(ProductReviewStatus.Rejected, decided[refused], "A rejected review is gone, so nobody can change their mind.");

        var history = (await admin.GetController<IAuditController>().GetItemHistory(AuditItemType.Product, productId.ToString(), cancellationToken)).Items;
        var decisions = history.Where(row => row.Changes.Any(change => change.Field is "ReviewStatus"))
                               .Select(row => (row.Changes.Single(change => change.Field is "Review").After!, row.Changes.Single(change => change.Field is "ReviewStatus").After!));
        Assert.AreSequenceEqual(new[] { ("Lovely", nameof(ProductReviewStatus.Approved)), ("Buy followers at my site", nameof(ProductReviewStatus.Rejected)) }, decisions, SequenceOrder.InAnyOrder, "The activity log doesn't say what was decided about which review.");
    }

    /// <summary>A single 5 doesn't put a product above one that many shoppers rated almost as high.</summary>
    [TestMethod]
    public async Task TheDashboardsMostLovedProducts_Should_WeighHowManyRatedThem()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        await using var admin = server.CreateAppClient();
        var (_, userId) = await TestAccountUtils.CreateAndSignIn(admin, cancellationToken);
        await using var grant = await TestAccountUtils.MakeGlobalAdmin(admin, userId, cancellationToken);

        var products = await admin.GetController<IDashboardController>().GetMostLovedProducts(cancellationToken);
        var weights = products.Select(product => Math.Round((product.AverageRating!.Value * product.RatingsCount + 15) / (product.RatingsCount + 5), 6)).ToArray();

        Assert.HasCount(5, products);
        Assert.AreSequenceEqual(weights.OrderDescending(), weights);
    }

    private async Task<(Guid ProductId, Guid[] ReviewIds)> AddProductWithReviews(AppTestServer server, params string[] texts)
    {
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var product = new Product
        {
            Id = Guid.CreateVersion7(),
            ShortId = Random.Shared.Next(1_000_000, int.MaxValue),
            Name = $"Reviewed {Guid.NewGuid():N}"[..20],
            Price = 20,
            CategoryId = await dbContext.Categories.IgnoreQueryFilters()
                //#if (multitenant == true)
                .Where(c => c.TenantId == TenantConfiguration.FallbackTenantId)
                //#endif
                .OrderBy(c => c.Name).Select(c => c.Id).FirstAsync(TestContext.CancellationToken),
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        };

        ProductReview[] reviews = [.. texts.Select((text, index) => new ProductReview
        {
            Id = Guid.CreateVersion7(),
            Product = product,
            Rating = 5,
            Text = text,
            CreatedOn = DateTimeOffset.UtcNow.AddMinutes(index),
            //#if (multitenant == true)
            TenantId = TenantConfiguration.FallbackTenantId
            //#endif
        })];

        await dbContext.ProductReviews.AddRangeAsync(reviews, TestContext.CancellationToken);
        await dbContext.SaveChangesAsync(TestContext.CancellationToken);

        return (product.Id, [.. reviews.Select(review => review.Id)]);
    }
}
