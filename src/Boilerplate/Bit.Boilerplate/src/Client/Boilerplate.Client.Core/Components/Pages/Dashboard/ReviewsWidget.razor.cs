using Boilerplate.Shared.Features.Dashboard;

namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

public partial class ReviewsWidget
{
    [AutoInject] private IDashboardController dashboardController = default!;

    protected override Task<ReviewsSummaryResponseDto> Load(CancellationToken cancellationToken) => dashboardController.GetReviewsSummary(cancellationToken);
}
