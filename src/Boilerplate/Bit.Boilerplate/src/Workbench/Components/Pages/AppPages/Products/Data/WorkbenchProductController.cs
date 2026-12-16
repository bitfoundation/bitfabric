using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products.Data;

/// <summary>
/// The stand-in for the app's <see cref="IProductController"/> the Products page reads: the sample catalog the activity log's
/// rows are about (See AuditSampleRows), filtered, ordered and paged by the OData query the page sends. A product deleted in
/// a view stays deleted there.
/// </summary>
public sealed class WorkbenchProductController(WorkbenchScenarioState scenarioState)
    : WorkbenchStandIn(scenarioState, "products"), IProductController, ICloneable
{
    private AppQueryStringCollection query = new();

    private readonly List<ProductDto> products = [.. AuditSampleRows.Products.Select((product, index) => new ProductDto
    {
        Id = product.Id,
        ShortId = index + 1,
        Name = product.Name,
        CategoryName = product.Category,
        Price = product.Price,
        CurrencyIso = "USD",
        CurrencySymbol = "$",
        Version = 1
    })];

    public Task<PagedResponse<ProductDto>> GetProducts(CancellationToken cancellationToken)
        => Load("list", () => WorkbenchODataQuery.Apply(products, query), Empty, cancellationToken);

    public Task<PagedResponse<ProductDto>> SearchProducts(string searchQuery, CancellationToken cancellationToken)
        => Load("list", () => WorkbenchODataQuery.Apply(products.Where(product => product.Name?.Contains(searchQuery, StringComparison.CurrentCultureIgnoreCase) is true
                                                                                 || product.CategoryName?.Contains(searchQuery, StringComparison.CurrentCultureIgnoreCase) is true), query),
                Empty, cancellationToken);

    public Task Delete(Guid id, long version, CancellationToken cancellationToken)
        => Save(() => products.RemoveAll(product => product.Id == id), cancellationToken);

    public Task<ProductDto> Get(Guid id, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task<ProductDto> Create(ProductDto dto, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public Task<ProductDto> Update(ProductDto dto, CancellationToken cancellationToken) => throw NotUsedByTheWorkbench();

    public void AddQueryString(string key, object? value) => query[key] = value;

    public void AddQueryStrings(Dictionary<string, object?> queryString)
    {
        foreach (var (key, value) in queryString)
        {
            query[key] = value;
        }
    }

    public object Clone()
    {
        var clone = (WorkbenchProductController)MemberwiseClone();
        clone.query = new();
        clone.AddQueryStrings(query);
        return clone;
    }

    private static PagedResponse<ProductDto> Empty() => new([], 0);
}
