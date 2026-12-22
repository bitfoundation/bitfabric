namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class KpisWidget
{
    protected override Task<DashboardKpis> Load(CancellationToken cancellationToken) => DashboardSampleData.GetKpis(cancellationToken);

    private IEnumerable<KpiTile> Tiles(DashboardKpis kpis)
    {
        var currency = DashboardSampleData.Currency;

        yield return new(Localizer[nameof(AppStrings.DashboardRevenue)], kpis.Revenue.Value.ToString("C0", currency), Percent(kpis.Revenue.Change), kpis.Revenue.Change >= 0, BitIconName.Money);
        yield return new(Localizer[nameof(AppStrings.DashboardCarsSold)], kpis.CarsSold.Value.ToString("N0", currency), Percent(kpis.CarsSold.Change), kpis.CarsSold.Change >= 0, BitIconName.Car);
        yield return new(Localizer[nameof(AppStrings.DashboardTestDrives)], kpis.TestDrives.Value.ToString("N0", currency), Percent(kpis.TestDrives.Change), kpis.TestDrives.Change >= 0, BitIconName.EventDate);
        // A rate's change is in points: from 37.6% to 40.2% is 2.6 points up, not 6.9%.
        yield return new(Localizer[nameof(AppStrings.DashboardTestDriveToSale)], kpis.Conversion.Value.ToString("P1", currency), Points(kpis.Conversion.Change), kpis.Conversion.Change >= 0, BitIconName.FunnelChart);
    }

    private static string Percent(double change) => change.ToString("+0.0%;-0.0%", DashboardSampleData.Currency);

    // Isolated as left to right, or a right to left sentence moves the sign to the number's other side.
    private string Points(double change) => Localizer[nameof(AppStrings.DashboardPoints), $"\u2066{(change * 100).ToString("+0.0;-0.0", DashboardSampleData.Currency)}\u2069"];

    private record KpiTile(string Label, string Value, string Change, bool IsUp, string IconName);
}
