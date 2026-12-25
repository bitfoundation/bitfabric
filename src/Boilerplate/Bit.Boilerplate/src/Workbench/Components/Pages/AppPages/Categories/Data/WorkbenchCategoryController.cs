using Boilerplate.Shared.Features.Categories;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Categories.Data;

/// <summary>
/// The stand-in for the app's <see cref="ICategoryController"/>: the sample store's categories (See SampleCatalog),
/// with the number of its products each has, for the Categories page and the product form's category list. What a view adds,
/// changes or deletes stays there.
/// </summary>
public sealed class WorkbenchCategoryController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "categories"), ICategoryController
{
    private readonly List<CategoryDto> categories = [.. SampleCatalog.Categories.Select(category => Category(category.Number, category.Name, category.Color))];

    public Task<PagedResponse<CategoryDto>> GetCategories(CancellationToken cancellationToken)
        => Load("list", () => Paged(categories), NoRows<CategoryDto>, cancellationToken);

    public Task<List<CategoryDto>> Get(CancellationToken cancellationToken)
        => Load("all", () => categories.ToList(), () => [], cancellationToken);

    public Task<CategoryDto> Get(Guid id, CancellationToken cancellationToken)
        => Load("one", () => categories.Single(category => category.Id == id), () => categories.Single(category => category.Id == id), cancellationToken);

    public Task<CategoryDto> Create(CategoryDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var created = Copy(dto);
            created.Id = Guid.NewGuid();
            created.Version = 1;
            categories.Add(created);
            return created;
        }, cancellationToken);

    public Task<CategoryDto> Update(CategoryDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            var updated = Copy(dto);
            updated.Version++;
            categories[categories.FindIndex(category => category.Id == dto.Id)] = updated;
            return updated;
        }, cancellationToken);

    public Task Delete(Guid id, long version, CancellationToken cancellationToken)
        => Save(() => categories.RemoveAll(category => category.Id == id), cancellationToken);

    public static CategoryDto Category(int number, string name, string color) => new()
    {
        Id = SampleCatalog.CategoryId(number),
        Name = name,
        Color = color,
        ProductsCount = SampleCatalog.Products().Count(product => product.CategoryName == name),
        Version = 1
    };
}
