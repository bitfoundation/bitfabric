//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Dashboard;
using Boilerplate.Server.Api.Features.Products;

namespace Boilerplate.Server.Api.Features.Dashboard;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]"),
    Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS),
    //#if (multitenant == true)
    Authorize(Policy = AuthPolicies.TENANT_SELECTED),
    //#endif
    Authorize(Policy = AppFeatures.AdminPanel.Dashboard_View)]
public partial class DashboardController : AppControllerBase, IDashboardController
{
    [HttpGet, EnableQuery]
    public IQueryable<ProductsCountPerCategoryResponseDto> GetProductsCountPerCategoryStats()
    {
        return DbContext.Categories
                        .Select(c => new ProductsCountPerCategoryResponseDto()
                        {
                            CategoryName = c.Name,
                            CategoryColor = c.Color,
                            ProductCount = c.Products!.Count()
                        });
    }

    [HttpGet]
    public async Task<List<ProductDto>> GetMostLovedProducts(CancellationToken cancellationToken)
    {
        return await DbContext.Products
            .Where(p => p.Ratings.Any())
            // As if each had five ratings of 3 more, or a single 5 would come before fifty that average 4.9.
            .OrderByDescending(p => (p.Ratings.Sum(rating => rating.Stars) + 15.0) / (p.Ratings.Count() + 5))
            .ThenBy(p => p.ShortId)
            .Take(5)
            .Project()
            .ToListAsync(cancellationToken);
    }

    [HttpGet]
    public async Task<ReviewsSummaryResponseDto> GetReviewsSummary(CancellationToken cancellationToken)
    {
        var reviewsCounts = await DbContext.ProductReviews
            .GroupBy(review => review.Status)
            .Select(reviews => new { Status = reviews.Key, Count = reviews.Count() })
            .ToDictionaryAsync(reviews => reviews.Status, reviews => reviews.Count, cancellationToken);

        return new()
        {
            AverageRating = await DbContext.ProductRatings.AverageAsync(rating => (double?)rating.Stars, cancellationToken),
            RatingsCount = await DbContext.ProductRatings.CountAsync(cancellationToken),
            ReviewsCount = reviewsCounts.GetValueOrDefault(ProductReviewStatus.Approved),
            PendingReviewsCount = reviewsCounts.GetValueOrDefault(ProductReviewStatus.Pending),
            LatestReviews = await DbContext.ProductReviews
                .Where(review => review.Status != ProductReviewStatus.Rejected)
                // The ones that wait for the admin first.
                .OrderBy(review => review.Status == ProductReviewStatus.Pending ? 0 : 1)
                .ThenByDescending(review => review.CreatedOn)
                .Take(4)
                .Select(review => new LatestReviewDto
                {
                    Id = review.Id,
                    ProductId = review.ProductId,
                    ProductName = review.Product!.Name,
                    AuthorName = review.AuthorName,
                    Rating = review.Rating,
                    Text = review.Text,
                    CreatedOn = review.CreatedOn,
                    Status = review.Status
                })
                .ToListAsync(cancellationToken)
        };
    }
}
