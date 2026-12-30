//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Sales.Data;

/// <summary>
/// The stand-in for the app's <see cref="IProductViewController"/>, which the Sales module's home and product pages read: the
/// sample store (See SampleCatalog) as the view's switches make it (See StoreSwitches), and a product's siblings and similar
/// products from it. A rating a view gives counts in that view; a review it sends waits for an admin, so it doesn't show.
/// </summary>
public sealed class WorkbenchProductViewController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "product-view"), IProductViewController
{
    private readonly List<ProductDto> products = Store(scenarioState.Scenario);

    private bool IsMixed => ScenarioState.Scenario.Data is WorkbenchDataState.Mixed;

    /// <summary>The home page's featured products, its list and the list's next pages each have a name, so in Error each fails once.</summary>
    public Task<List<ProductDto>> Get(CancellationToken cancellationToken)
        => Load(QueryOption("$orderby")?.StartsWith(nameof(ProductDto.IsFeatured), StringComparison.Ordinal) is true ? "featured" : QueryOption("$skip") is null or "0" ? "list" : "more",
                () => Paged(products).Items.ToList(), () => [], cancellationToken);

    //#if (database == "PostgreSQL" || database == "SqlServer")
    public Task<List<ProductDto>> Search(string searchQuery, CancellationToken cancellationToken)
        => Load(QueryOption("$skip") is null or "0" ? "list" : "more",
                () => Paged(products.Where(product => product.Name?.Contains(searchQuery, StringComparison.CurrentCultureIgnoreCase) is true
                                                      || product.CategoryName?.Contains(searchQuery, StringComparison.CurrentCultureIgnoreCase) is true)).Items.ToList(),
                () => [], cancellationToken);

    //#endif
    /// <summary>In Mixed the product itself always comes, as without it the page has no parts to mix.</summary>
    public Task<ProductDto> Get(int id, CancellationToken cancellationToken)
        => IsMixed ? Save(() => Find(id), cancellationToken) : Load("one", () => Find(id), () => Unrated(Find(id)), cancellationToken);

    public Task<List<ProductDto>> GetSimilar(int id, CancellationToken cancellationToken)
        => Load("similar", () => Paged(products.Where(product => product.ShortId != id && product.CategoryName != Find(id).CategoryName)).Items.ToList(), () => [], cancellationToken);

    public Task<List<ProductDto>> GetSiblings(int id, CancellationToken cancellationToken)
        => Load("siblings", () => products.Where(product => product.ShortId != id && product.CategoryName == Find(id).CategoryName).OrderBy(product => Math.Abs(product.ShortId - id)).ToList(), () => [], cancellationToken);

    public Task<List<CategoryDto>> GetCategories(CancellationToken cancellationToken)
        => Load("categories", () => SampleCatalog.Categories.Select(category => new CategoryDto
        {
            Id = SampleCatalog.CategoryId(category.Number),
            Name = Text(ScenarioState.Scenario, category.Name, 64),
            Color = category.Color,
            CoverImageId = category.Cover is null ? null : SampleProductImages.IdOf(category.Cover),
            ProductsCount = products.Count(product => product.CategoryId == SampleCatalog.CategoryId(category.Number)),
            Version = 1
        }).Where(category => category.ProductsCount > 0).ToList(),
        // In Mixed they fail instead, as the server counts no products only in a store without any.
        () => IsMixed ? throw new WorkbenchSimulatedException("categories") : [], cancellationToken);

    public Task<PagedResponse<ProductReviewDto>> GetReviews(int id, CancellationToken cancellationToken)
        => Load("reviews", () =>
        {
            var reviews = SampleCatalog.ReviewsOf(Find(id).ShortId).Where(review => review.Status is ProductReviewStatus.Approved).ToList();
            reviews.FirstOrDefault()?.Text = Text(ScenarioState.Scenario, reviews[0].Text!, 1000);
            return Paged(reviews);
        }, NoRows<ProductReviewDto>, cancellationToken);

    public Task<ProductDto> Rate(int id, ProductRatingDto dto, CancellationToken cancellationToken)
        => Save(() => WithRating(id, dto.Stars), cancellationToken);

    public Task<ProductDto> AddReview(int id, Guid visitorId, ProductReviewDto dto, CancellationToken cancellationToken)
        => Save(() => WithRating(id, dto.Rating), cancellationToken);

    private ProductDto WithRating(int id, int stars)
    {
        var product = Find(id);
        product.RatingCounts[stars - 1]++;
        product.RatingsCount++;
        product.AverageRating = product.RatingCounts.Select((count, index) => count * (index + 1d)).Sum() / product.RatingsCount;
        return product;
    }

    private static List<ProductDto> Store(WorkbenchScenario scenario)
    {
        var products = SampleCatalog.Products();

        if (int.TryParse(scenario.GetSwitch(StoreSwitches.Amount), CultureInfo.InvariantCulture, out var amount))
        {
            products = [.. products.Take(amount)];
        }

        foreach (var product in products)
        {
            product.Name = Text(scenario, product.Name!, 64);
            product.Summary = Text(scenario, product.Summary!, 160);
            product.CategoryName = Text(scenario, product.CategoryName!, 64);
        }

        return products;
    }

    /// <summary>The text, or said again until it's as long as its DTO lets it be, in a view that asks for long texts.</summary>
    private static string Text(WorkbenchScenario scenario, string text, int maxLength)
        => scenario.GetSwitch(StoreSwitches.Texts) is StoreSwitches.LongTexts ? string.Join(' ', Enumerable.Repeat(text, (maxLength / text.Length) + 1))[..maxLength].TrimEnd() : text;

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
