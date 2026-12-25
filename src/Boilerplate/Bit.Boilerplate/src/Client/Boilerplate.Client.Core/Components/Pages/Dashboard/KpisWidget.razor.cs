namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class KpisWidget
{
    protected override Task<DashboardKpis> Load(CancellationToken cancellationToken) => DashboardSampleData.GetKpis(cancellationToken);

    private IEnumerable<KpiTile> Tiles(DashboardKpis kpis)
    {
        var currency = DashboardSampleData.Currency;

        yield return new(Localizer[nameof(AppStrings.DashboardRevenue)], kpis.Revenue.Value.ToString("C0", currency), Percent(kpis.Revenue.Change), kpis.Revenue.Change >= 0, BitIconName.Money);
        yield return new(Localizer[nameof(AppStrings.DashboardOrders)], kpis.Orders.Value.ToString("N0", currency), Percent(kpis.Orders.Change), kpis.Orders.Change >= 0, BitIconName.ShoppingCart);
        yield return new(Localizer[nameof(AppStrings.DashboardVisits)], kpis.Visits.Value.ToString("N0", currency), Percent(kpis.Visits.Change), kpis.Visits.Change >= 0, BitIconName.People);
        // A rate's change is in points: from 2.3% to 2.6% is 0.3 points up, not 13%.
        yield return new(Localizer[nameof(AppStrings.DashboardVisitToOrder)], kpis.Conversion.Value.ToString("P1", currency), Points(kpis.Conversion.Change), kpis.Conversion.Change >= 0, BitIconName.FunnelChart);
    }

    private static string Percent(double change) => change.ToString("+0.0%;-0.0%", DashboardSampleData.Currency);

    // Isolated as left to right, or a right to left sentence moves the sign to the number's other side.
    private string Points(double change) => Localizer[nameof(AppStrings.DashboardPoints), $"\u2066{(change * 100).ToString("+0.0;-0.0", DashboardSampleData.Currency)}\u2069"];

    private record KpiTile(string Label, string Value, string Change, bool IsUp, string IconName);
}
