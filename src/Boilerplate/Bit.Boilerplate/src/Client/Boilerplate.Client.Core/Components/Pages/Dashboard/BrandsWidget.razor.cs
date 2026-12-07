namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class BrandsWidget
{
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
                Legend = new BitChartLegendOptions { Placement = BitPlacement.Bottom }
            }
        }
    };

    protected override Task<DashboardBrandShare[]> Load(CancellationToken cancellationToken) => DashboardSampleData.GetSalesByBrand(cancellationToken);

    protected override void OnDataLoaded(DashboardBrandShare[] brands)
    {
        config.Data = new()
        {
            Labels = [.. brands.Select(b => b.Brand)],
            Datasets = [new() { Data = [.. brands.Select(b => (double?)b.CarsSold)], SpacingArc = 2, BorderRadius = 4 }]
        };

        var top = brands.MaxBy(b => b.CarsSold)!;
        Description = Localizer[nameof(AppStrings.DashboardSalesByBrandSummary), brands.Sum(b => b.CarsSold), top.CarsSold, top.Brand];
    }
}
