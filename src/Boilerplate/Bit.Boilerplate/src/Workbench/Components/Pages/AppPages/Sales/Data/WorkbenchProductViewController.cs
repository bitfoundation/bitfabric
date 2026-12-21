using Boilerplate.Shared.Features.Categories;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Sales.Data;

/// <summary>
/// The stand-in for the app's <see cref="IProductViewController"/>, which the Sales module's home and product pages read: the
/// sample catalog (See AuditSampleRows), its brands as the categories, and a product's siblings and similar products from it.
/// </summary>
public sealed class WorkbenchProductViewController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "product-view"), IProductViewController
{
    private static readonly ProductDto[] products = [.. AuditSampleRows.Products.Select((product, index) => new ProductDto
    {
        Id = product.Id,
        ShortId = index + 1,
        Name = product.Name,
        CategoryId = AuditSampleRows.Brands.Where(brand => brand.Name == product.Category).Select(brand => AuditSampleRows.CategoryId(brand.Number)).FirstOrDefault(),
        CategoryName = product.Category,
        Price = product.Price,
        CurrencyIso = "USD",
        CurrencySymbol = "$",
        DescriptionText = $"The {product.Category} {product.Name}, electric, with free delivery and a test drive at home.",
        DescriptionHTML = $"<p>The {product.Category} {product.Name}, electric, with free delivery and a test drive at home.</p>",
        Version = 1
    })];

    public Task<List<ProductDto>> Get(CancellationToken cancellationToken)
        => Load("list", () => Paged(products).Items.ToList(), () => [], cancellationToken);

    public Task<ProductDto> Get(int id, CancellationToken cancellationToken)
        => Load("one", () => Find(id), () => Find(id), cancellationToken);

    public Task<List<ProductDto>> GetSimilar(int id, CancellationToken cancellationToken)
        => Load("similar", () => products.Where(product => product.ShortId != id && product.CategoryName != Find(id).CategoryName).Take(4).ToList(), () => [], cancellationToken);

    public Task<List<ProductDto>> GetSiblings(int id, CancellationToken cancellationToken)
        => Load("siblings", () => products.Where(product => product.ShortId != id && product.CategoryName == Find(id).CategoryName).ToList(), () => [], cancellationToken);

    public Task<List<CategoryDto>> GetCategories(CancellationToken cancellationToken)
        => Load("categories", () => AuditSampleRows.Brands.Select(brand => new CategoryDto
        {
            Id = AuditSampleRows.CategoryId(brand.Number),
            Name = brand.Name,
            Color = brand.Color,
            ProductsCount = products.Count(product => product.CategoryName == brand.Name),
            Version = 1
        }).ToList(), () => [], cancellationToken);

    private static ProductDto Find(int id) => products.FirstOrDefault(product => product.ShortId == id) ?? products[0];
}
