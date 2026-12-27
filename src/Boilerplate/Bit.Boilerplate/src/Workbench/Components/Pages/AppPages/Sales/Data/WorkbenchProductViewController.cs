using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Sales.Data;

/// <summary>
/// The stand-in for the app's <see cref="IProductViewController"/>, which the Sales module's home and product pages read: the
/// sample store (See SampleCatalog), and a product's siblings and similar products from it. A rating a view gives counts in
/// that view; a review it sends waits for an admin, so it doesn't show.
/// </summary>
public sealed class WorkbenchProductViewController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "product-view"), IProductViewController
{
    private readonly List<ProductDto> products = SampleCatalog.Products();

    public Task<List<ProductDto>> Get(CancellationToken cancellationToken)
        => Load("list", () => Paged(products).Items.ToList(), () => [], cancellationToken);

    public Task<ProductDto> Get(int id, CancellationToken cancellationToken)
        => Load("one", () => Find(id), () => Unrated(Find(id)), cancellationToken);

    public Task<List<ProductDto>> GetSimilar(int id, CancellationToken cancellationToken)
        => Load("similar", () => Paged(products.Where(product => product.ShortId != id && product.CategoryName != Find(id).CategoryName)).Items.ToList(), () => [], cancellationToken);

    public Task<List<ProductDto>> GetSiblings(int id, CancellationToken cancellationToken)
        => Load("siblings", () => products.Where(product => product.ShortId != id && product.CategoryName == Find(id).CategoryName).ToList(), () => [], cancellationToken);

    public Task<List<CategoryDto>> GetCategories(CancellationToken cancellationToken)
        => Load("categories", () => SampleCatalog.Categories.Select(category => new CategoryDto
        {
            Id = SampleCatalog.CategoryId(category.Number),
            Name = category.Name,
            Color = category.Color,
            CoverImageId = category.Cover is null ? null : SampleProductImages.IdOf(category.Cover),
            ProductsCount = products.Count(product => product.CategoryName == category.Name),
            Version = 1
        }).ToList(), () => [], cancellationToken);

    public Task<PagedResponse<ProductReviewDto>> GetReviews(int id, CancellationToken cancellationToken)
        => Load("reviews", () => Paged(SampleCatalog.ReviewsOf(Find(id).ShortId).Where(review => review.Status is ProductReviewStatus.Approved)), NoRows<ProductReviewDto>, cancellationToken);

    public Task<ProductDto> Rate(int id, ProductRatingDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var product = Find(id);
            product.RatingCounts[dto.Stars - 1]++;
            product.RatingsCount++;
            product.AverageRating = product.RatingCounts.Select((count, index) => count * (index + 1d)).Sum() / product.RatingsCount;
            return product;
        }, cancellationToken);

    public Task AddReview(int id, Guid visitorId, ProductReviewDto dto, CancellationToken cancellationToken) => Save(() => { }, cancellationToken);

    /// <summary>A product nobody has rated or reviewed yet, as its reviews are when empty.</summary>
    private static ProductDto Unrated(ProductDto product)
    {
        var unrated = Copy(product);
        unrated.RatingCounts = [0, 0, 0, 0, 0];
        unrated.RatingsCount = unrated.ReviewsCount = 0;
        unrated.AverageRating = null;
        return unrated;
    }

    private ProductDto Find(int id) => products.FirstOrDefault(product => product.ShortId == id) ?? products[0];
}
