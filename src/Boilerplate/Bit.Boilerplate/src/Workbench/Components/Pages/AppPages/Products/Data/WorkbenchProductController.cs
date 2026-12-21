using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products.Data;

/// <summary>
/// The stand-in for the app's <see cref="IProductController"/>, which the Products page and the product form read: the sample
/// catalog the activity log's rows are about (See AuditSampleRows), filtered, ordered and paged by the OData query the page
/// sends. What a view adds, changes or deletes stays there.
/// </summary>
public sealed class WorkbenchProductController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "products"), IProductController
{
    private readonly List<ProductDto> products = [.. AuditSampleRows.Products.Select((product, index) => new ProductDto
    {
        Id = product.Id,
        ShortId = index + 1,
        Name = product.Name,
        CategoryId = AuditSampleRows.Brands.Where(brand => brand.Name == product.Category).Select(brand => AuditSampleRows.CategoryId(brand.Number)).FirstOrDefault(),
        CategoryName = product.Category,
        Price = product.Price,
        CurrencyIso = "USD",
        CurrencySymbol = "$",
        Version = 1
    })];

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
}
