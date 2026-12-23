using Boilerplate.Shared.Features.Dashboard;

namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class ProductsPerCategoryWidget
{
    [AutoInject] private IDashboardController dashboardController = default!;

    private string? Description;

    private readonly BitChartConfig config = new()
    {
        Type = BitChartType.Doughnut,
        Options = new BitChartOptions
        {
            MaintainAspectRatio = false,
            CutoutPercentage = 65,
            Culture = CultureInfo.CurrentCulture,
            Plugins = new BitChartPluginOptions
            {
                Legend = new BitChartLegendOptions { Placement = BitPlacement.Bottom, Labels = new() { UsePointStyle = true, Padding = 4 } }
            }
        }
    };

    protected override Task<List<ProductsCountPerCategoryResponseDto>> Load(CancellationToken cancellationToken)
        => dashboardController.GetProductsCountPerCategoryStats(cancellationToken);

    protected override void OnDataLoaded(List<ProductsCountPerCategoryResponseDto> categories)
    {
        config.Data = new()
        {
            Labels = [.. categories.Select(c => c.CategoryName ?? string.Empty)],
            Datasets =
            [
                new()
                {
                    Data = [.. categories.Select(c => (double?)c.ProductCount)],
                    BackgroundColors = categories.All(c => string.IsNullOrWhiteSpace(c.CategoryColor) is false) ? [.. categories.Select(c => c.CategoryColor!)] : null,
                    SpacingArc = 2,
                    BorderRadius = 4
                }
            ]
        };

        var top = categories.MaxBy(c => c.ProductCount);
        Description = top is null ? null : Localizer[nameof(AppStrings.DashboardProductsPerCategorySummary), categories.Sum(c => c.ProductCount), categories.Count, top.CategoryName ?? string.Empty];
    }
}
