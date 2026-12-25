using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Dashboard;

namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class MostLovedProductsWidget
{
    [AutoInject] private IDashboardController dashboardController = default!;

    protected override Task<List<ProductDto>> Load(CancellationToken cancellationToken) => dashboardController.GetMostLovedProducts(cancellationToken);
}
