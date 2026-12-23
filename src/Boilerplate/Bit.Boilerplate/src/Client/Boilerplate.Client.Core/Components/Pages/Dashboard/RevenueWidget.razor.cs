namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class RevenueWidget
{
    private string? Description;

    private readonly BitChartConfig config = new()
    {
        Type = BitChartType.Line,
        Options = new BitChartOptions
        {
            MaintainAspectRatio = false,
            Culture = CultureInfo.CurrentCulture,
            Plugins = new BitChartPluginOptions
            {
                Legend = new BitChartLegendOptions { Placement = BitPlacement.Bottom, Labels = new() { UsePointStyle = true } },
                Tooltip = new() { LabelFormatter = (_, value) => value.ToString("C0", DashboardSampleData.Currency) }
            },
            Scales =
            {
                ["x"] = new BitChartScaleOptions { Id = "x", Type = BitChartScaleType.Category, Grid = new() { Display = false }, Ticks = new() { MaxRotation = 0, AutoSkip = false } },
                ["y"] = new BitChartScaleOptions
                {
                    Id = "y",
                    Type = BitChartScaleType.Linear,
                    BeginAtZero = true,
                    Ticks = new() { Callback = (value, _) => Compact(value), MaxTicksLimit = 6 }
                }
            }
        }
    };

    protected override Task<DashboardMonthlyRevenue[]> Load(CancellationToken cancellationToken) => DashboardSampleData.GetMonthlyRevenue(cancellationToken);

    protected override void OnDataLoaded(DashboardMonthlyRevenue[] months)
    {
        config.Data = new()
        {
            Labels = [.. months.Select(m => m.Month.ToString("MMM", CultureInfo.CurrentCulture))],
            Datasets =
            [
                new()
                {
                    Label = Localizer[nameof(AppStrings.DashboardLast12Months)],
                    Data = [.. months.Select(m => (double?)m.Revenue)],
                    Fill = BitChartFillMode.Origin,
                    Tension = 0.35,
                    BorderWidth = 2.5,
                    PointRadius = 0
                },
                new()
                {
                    Label = Localizer[nameof(AppStrings.DashboardTheYearBefore)],
                    Data = [.. months.Select(m => (double?)m.RevenueAYearBefore)],
                    BorderDash = [6, 4],
                    Tension = 0.35,
                    BorderWidth = 1.5,
                    PointRadius = 0
                }
            ]
        };

        // Every other month, counted from the latest: the axis itself keeps the last label at an uneven distance.
        config.Options.Scales["x"].Ticks.Callback = (index, _) => (months.Length - 1 - (int)index) % 2 is 0 ? config.Data.Labels[(int)index] : string.Empty;

        var total = months.Sum(m => m.Revenue);
        var before = months.Sum(m => m.RevenueAYearBefore);
        Description = Localizer[nameof(AppStrings.DashboardRevenueSummary),
                                total.ToString("C0", DashboardSampleData.Currency),
                                ((double)((total - before) / before)).ToString("P0", DashboardSampleData.Currency)];
    }

    private static string Compact(double value) => value switch
    {
        >= 1_000_000 => (value / 1_000_000).ToString("$0.#M", DashboardSampleData.Currency),
        >= 1_000 => (value / 1_000).ToString("$0K", DashboardSampleData.Currency),
        _ => value.ToString("$0", DashboardSampleData.Currency)
    };
}
