using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Dashboard;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Dashboard.Data;

/// <summary>
/// The stand-in for the app's <see cref="IDashboardController"/>: the numbers of a sample product catalog, counted the way
/// the server counts them (DashboardController), each widget's in the view's data state.
/// </summary>
public sealed class WorkbenchDashboardController(WorkbenchScenarioState scenarioState)
    : WorkbenchStandIn(scenarioState, "dashboard"), IDashboardController
{
    /// <summary>The catalog's categories, with their chart colors and how many products each has.</summary>
    private static readonly (string Name, string Color, int ProductCount)[] categories =
    [
        ("Kitchen", "#2A9D8F", 19),
        ("Lighting", "#E9A23B", 8),
        ("Bags", "#B5545C", 7),
        ("Decor", "#6D8B74", 8),
        ("Desk", "#5B7DB1", 8)
    ];

    public Task<List<ProductsCountPerCategoryResponseDto>> GetProductsCountPerCategoryStats(CancellationToken cancellationToken)
        => Load("count-per-category", () => categories.Select(category => new ProductsCountPerCategoryResponseDto
        {
            CategoryName = category.Name,
            CategoryColor = category.Color,
            ProductCount = category.ProductCount
        }).ToList(), () => [], cancellationToken);

    public Task<List<ProductDto>> GetMostLovedProducts(CancellationToken cancellationToken)
        => Load("most-loved", () => SampleCatalog.Products().OrderByDescending(product => product.AverageRating).Take(5).ToList(), () => [], cancellationToken);

    public Task<ReviewsSummaryResponseDto> GetReviewsSummary(CancellationToken cancellationToken)
        => Load("reviews", () =>
        {
            var products = SampleCatalog.Products();
            var ratingsCount = products.Sum(product => product.RatingsCount);

            return new ReviewsSummaryResponseDto
            {
                RatingsCount = ratingsCount,
                AverageRating = products.Sum(product => product.AverageRating * product.RatingsCount) / ratingsCount,
                ReviewsCount = products.Sum(product => product.ReviewsCount),
                PendingReviewsCount = products.Sum(product => product.PendingReviewsCount),
                LatestReviews = [.. products
                    .SelectMany(product => SampleCatalog.ReviewsOf(product.ShortId).Select(review => new LatestReviewDto
                    {
                        Id = review.Id,
                        ProductId = product.Id,
                        ProductName = product.Name,
                        AuthorName = review.AuthorName,
                        Rating = review.Rating,
                        Text = review.Text,
                        CreatedOn = review.CreatedOn,
                        Status = review.Status
                    }))
                    .Where(review => review.Status is not ProductReviewStatus.Rejected)
                    .OrderBy(review => review.Status is ProductReviewStatus.Pending ? 0 : 1)
                    .ThenByDescending(review => review.CreatedOn)
                    .Take(4)]
            };
        }, () => new(), cancellationToken);
}
