using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Shared.Features.Dashboard;

[Route("api/v1/[controller]/[action]/"), AuthorizedApi]
public interface IDashboardController : IAppController
{
    [HttpGet]
    Task<List<ProductsCountPerCategoryResponseDto>> GetProductsCountPerCategoryStats(CancellationToken cancellationToken) => default!;

    [HttpGet]
    Task<List<ProductDto>> GetMostLovedProducts(CancellationToken cancellationToken);

    [HttpGet]
    Task<ReviewsSummaryResponseDto> GetReviewsSummary(CancellationToken cancellationToken);
}
