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
        ("Kitchen", "#2A9D8F", 19),
        ("Lighting", "#E9A23B", 8),
        ("Bags", "#B5545C", 7),
        ("Decor", "#6D8B74", 8),
        ("Desk", "#5B7DB1", 8)
    ];

    public Task<List<ProductsCountPerCategoryResponseDto>> GetProductsCountPerCategoryStats(CancellationToken cancellationToken)
        => Load("count-per-category", () => categories.Select(category => new ProductsCountPerCategoryResponseDto
        {
            CategoryName = category.Name,
            CategoryColor = category.Color,
            ProductCount = category.ProductCount
        }).ToList(), () => [], cancellationToken);
}
