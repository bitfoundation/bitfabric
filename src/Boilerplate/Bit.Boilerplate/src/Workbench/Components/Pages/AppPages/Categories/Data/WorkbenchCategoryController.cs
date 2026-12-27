using Boilerplate.Shared.Features.Categories;
using Boilerplate.Shared.Infrastructure.Exceptions;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Categories.Data;

/// <summary>
/// The stand-in for the app's <see cref="ICategoryController"/>: the sample store's categories (See SampleCatalog),
/// with the number of its products each has, for the Categories page and the product form's category list. What a view adds,
/// changes or deletes stays there. A name that is taken, an old copy and deleting one that still has products are refused, as on
/// the server.
/// </summary>
public sealed class WorkbenchCategoryController(WorkbenchScenarioState scenarioState, IStringLocalizer<AppStrings> localizer)
    : WorkbenchQueryStandIn(scenarioState, "categories"), ICategoryController
{
    /// <summary>The switch for what the server answers to a change.</summary>
    public const string AnswerSwitch = "answer";

    /// <summary>The <see cref="AnswerSwitch"/> value under which someone else changes a category right before the view first does.</summary>
    public const string ChangedMeanwhile = "changed";

    private readonly List<CategoryDto> categories = WorkbenchSampleRows.Of(scenarioState.Scenario,
        few: [.. SampleCatalog.Categories.Select(category => Category(category.Number, category.Name, category.Color))],
        more: number => new()
        {
            Id = SampleCatalog.CategoryId(number),
            Name = $"Category {number:0000}",
            Color = SampleCatalog.Categories[number % SampleCatalog.Categories.Length].Color,
            ProductsCount = number % 10 * 350,
            Version = 1
        });

    public Task<PagedResponse<CategoryDto>> GetCategories(CancellationToken cancellationToken)
        => Load("list", () => Paged(categories), () => Paged(categories), cancellationToken);

    public Task<List<CategoryDto>> Get(CancellationToken cancellationToken)
        => Load("all", () => categories.ToList(), () => [], cancellationToken);

    public Task<CategoryDto> Get(Guid id, CancellationToken cancellationToken)
        => Load("one", () => categories.Single(category => category.Id == id), () => categories.Single(category => category.Id == id), cancellationToken);

    public Task<CategoryDto> Create(CategoryDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            RefuseATakenName(dto);

            var created = Copy(dto);
            created.Id = Guid.NewGuid();
            created.Version = 1;
            categories.Add(created);
            return created;
        }, cancellationToken);

    public Task<CategoryDto> Update(CategoryDto dto, CancellationToken cancellationToken)
        => Save(() =>
        {
            RefuseATakenName(dto);
            RefuseAnOldCopy(dto.Id, dto.Version);

            var updated = Copy(dto);
            updated.Version++;
            categories[categories.FindIndex(category => category.Id == dto.Id)] = updated;
            return updated;
        }, cancellationToken);

    public Task Delete(Guid id, long version, CancellationToken cancellationToken)
        => Save(() =>
        {
            if (categories.Single(category => category.Id == id).ProductsCount > 0)
                throw new BadRequestException(localizer[nameof(AppStrings.CategoryNotEmpty)]);

            RefuseAnOldCopy(id, version);
            categories.RemoveAll(category => category.Id == id);
        }, cancellationToken);

    private void RefuseATakenName(CategoryDto dto)
    {
        if (categories.Exists(category => category.Id != dto.Id && category.Name == dto.Name))
            throw new ResourceValidationException((nameof(CategoryDto.Name), [localizer[nameof(AppStrings.DuplicateCategoryName), dto.Name!]]));
    }

    private void RefuseAnOldCopy(Guid id, long version)
    {
        var current = categories.Single(category => category.Id == id);

        if (current.Version is 1 && ScenarioState.Scenario.GetSwitch(AnswerSwitch) is ChangedMeanwhile)
        {
            current.Version++;
        }

        if (current.Version != version)
            throw new ConflictException(localizer[nameof(AppStrings.UpdateConcurrencyException)]);
    }

    public static CategoryDto Category(int number, string name, string color) => new()
    {
        Id = SampleCatalog.CategoryId(number),
        Name = name,
        Color = color,
        ProductsCount = SampleCatalog.Products().Count(product => product.CategoryName == name),
        Version = 1
    };
}
