namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class TopProductsWidget
{
    protected override Task<DashboardTopProduct[]> Load(CancellationToken cancellationToken) => DashboardSampleData.GetTopProducts(cancellationToken);
}
