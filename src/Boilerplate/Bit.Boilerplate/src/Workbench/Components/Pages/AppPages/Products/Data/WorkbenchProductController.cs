using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products.Data;

/// <summary>
/// The stand-in for the app's <see cref="IProductController"/>, which the Products page and the product form read: the sample
/// store (See SampleCatalog), filtered, ordered and paged by the OData query the page sends. What a view adds, changes or
/// deletes stays there, the answers to a product's reviews too.
/// </summary>
public sealed class WorkbenchProductController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "products"), IProductController
{
    private readonly List<ProductDto> products = SampleCatalog.Products();
    private readonly Dictionary<Guid, List<ProductReviewDto>> reviews = [];

    public Task<PagedResponse<ProductDto>> GetProducts(CancellationToken cancellationToken)
        => Load("list", () => Paged(products), NoRows<ProductDto>, cancellationToken);

    public Task<PagedResponse<ProductDto>> SearchProducts(string searchQuery, CancellationToken cancellationToken)
        => Load("list", () => Paged(products.Where(product => product.Name?.Contains(searchQuery, StringComparison.CurrentCultureIgnoreCase) is true
                                                              || product.CategoryName?.Contains(searchQuery, StringComparison.CurrentCultureIgnoreCase) is true)),
                NoRows<ProductDto>, cancellationToken);

    public Task Delete(Guid id, long version, CancellationToken cancellationToken)
        => Save(() => products.RemoveAll(product => product.Id == id), cancellationToken);

    public Task<ProductDto> Get(Guid id, CancellationToken cancellationToken)
        => Load("one", () => products.Single(product => product.Id == id), () => products.Single(product => product.Id == id), cancellationToken);

    public Task<ProductDto> Create(ProductDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var created = Copy(dto);
            created.Id = Guid.NewGuid();
            created.ShortId = products.Max(product => product.ShortId) + 1;
            created.CreatedOn = DateTimeOffset.Now;
            created.Version = 1;
            products.Add(created);
            return created;
        }, cancellationToken);

    public Task<ProductDto> Update(ProductDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var updated = Copy(dto);
            updated.Version++;
            products[products.FindIndex(product => product.Id == dto.Id)] = updated;
            return updated;
        }, cancellationToken);

    public Task<PagedResponse<ProductReviewDto>> GetReviews(Guid productId, CancellationToken cancellationToken)
        => Load("reviews", () => Paged(ReviewsOf(productId)), NoRows<ProductReviewDto>, cancellationToken);

    public Task SetReviewStatus(Guid reviewId, ProductReviewStatus status, CancellationToken cancellationToken)
        => Save(() => { reviews.Values.SelectMany(rows => rows).Single(review => review.Id == reviewId).Status = status; }, cancellationToken);

    public Task InvalidateCache(Guid id, CancellationToken cancellationToken)
        => Save(() => { }, cancellationToken);

    private List<ProductReviewDto> ReviewsOf(Guid productId)
    {
        if (reviews.TryGetValue(productId, out var rows) is false)
        {
            var number = products.Single(product => product.Id == productId).ShortId;
            reviews[productId] = rows = SampleCatalog.ProductId(number) == productId ? SampleCatalog.ReviewsOf(number) : [];
        }

        return rows;
    }
}
