using Boilerplate.Shared.Features.Dashboard;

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
        ("Ford", "#FFCD56", 8),
        ("Nissan", "#FF6384", 8),
        ("Benz", "#4BC0C0", 19),
        ("BMW", "#FF9124", 8),
        ("Tesla", "#2B88D8", 7)
    ];

    public Task<List<ProductsCountPerCategoryResponseDto>> GetProductsCountPerCategoryStats(CancellationToken cancellationToken)
        => Load("count-per-category", () => categories.Select(category => new ProductsCountPerCategoryResponseDto
        {
            CategoryName = category.Name,
            CategoryColor = category.Color,
            ProductCount = category.ProductCount
        }).ToList(), () => [], cancellationToken);
}
