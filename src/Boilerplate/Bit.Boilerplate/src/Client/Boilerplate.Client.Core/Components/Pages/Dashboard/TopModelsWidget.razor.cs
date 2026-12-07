namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class TopModelsWidget
{
    protected override Task<DashboardTopModel[]> Load(CancellationToken cancellationToken) => DashboardSampleData.GetTopModels(cancellationToken);
}
