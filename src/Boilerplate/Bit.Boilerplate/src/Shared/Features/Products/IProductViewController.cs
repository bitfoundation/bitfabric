//+:cnd:noEmit
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Shared.Features.Products;

[Route("api/v1/[controller]/[action]/")]
public interface IProductViewController : IAppController
{
    [HttpGet]
    Task<List<ProductDto>> Get(CancellationToken cancellationToken) => default!;

    //#if (database == "PostgreSQL" || database == "SqlServer")
    /// <summary>The products closest in meaning, closest first.</summary>
    [HttpGet("{?searchQuery}")]
    Task<List<ProductDto>> Search(string searchQuery, CancellationToken cancellationToken) => default!;

    //#endif
    [HttpGet("{id}")]
    Task<ProductDto> Get(int id, CancellationToken cancellationToken);

    [HttpGet("{id}")]
    Task<List<ProductDto>> GetSimilar(int id, CancellationToken cancellationToken) => default!;

    [HttpGet("{id}")]
    Task<List<ProductDto>> GetSiblings(int id, CancellationToken cancellationToken) => default!;

    [HttpGet]
    Task<List<CategoryDto>> GetCategories(CancellationToken cancellationToken);

    /// <summary>The approved ones.</summary>
    [HttpGet("{id}")]
    Task<PagedResponse<ProductReviewDto>> GetReviews(int id, CancellationToken cancellationToken) => default!;

    /// <summary>Anyone rates a product once, signed in or not, and rating it again changes it. The answer is the product with the rating counted in.</summary>
    [HttpPost("{id}")]
    Task<ProductDto> Rate(int id, ProductRatingDto dto, CancellationToken cancellationToken) => default!;

    /// <summary>Takes a signed-in shopper. The review shows once an admin approves it, and takes the place of the one they sent before; its stars count at once. The answer is the product with them counted in.</summary>
    /// <param name="visitorId"><inheritdoc cref="ProductRatingDto.VisitorId"/></param>
    [HttpPost("{id}/{visitorId}")]
    Task<ProductDto> AddReview(int id, Guid visitorId, ProductReviewDto dto, CancellationToken cancellationToken) => default!;
}
