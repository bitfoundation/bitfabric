namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class RecentOrdersWidget
{
    protected override Task<DashboardOrder[]> Load(CancellationToken cancellationToken) => DashboardSampleData.GetRecentOrders(cancellationToken);

    private static BitColor StatusColor(DashboardOrderStatus status) => status switch
    {
        DashboardOrderStatus.Pending => BitColor.Warning,
        DashboardOrderStatus.Paid => BitColor.Info,
        DashboardOrderStatus.Delivered => BitColor.Success,
        _ => BitColor.Error
    };

    private string StatusText(DashboardOrderStatus status) => status switch
    {
        DashboardOrderStatus.Pending => Localizer[nameof(AppStrings.DashboardOrderPending)],
        DashboardOrderStatus.Paid => Localizer[nameof(AppStrings.DashboardOrderPaid)],
        DashboardOrderStatus.Delivered => Localizer[nameof(AppStrings.DashboardOrderDelivered)],
        _ => Localizer[nameof(AppStrings.DashboardOrderCancelled)]
    };
}
