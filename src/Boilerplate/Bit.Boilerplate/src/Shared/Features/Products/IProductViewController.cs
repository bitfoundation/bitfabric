using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Shared.Features.Products;

[Route("api/v1/[controller]/[action]/")]
public interface IProductViewController : IAppController
{
    [HttpGet]
    Task<List<ProductDto>> Get(CancellationToken cancellationToken) => default!;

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

    /// <summary>Anyone rates a product, signed in or not. The answer is the product with the rating counted in.</summary>
    [HttpPost("{id}/{rating}")]
    Task<ProductDto> Rate(int id, int rating, CancellationToken cancellationToken) => default!;

    /// <summary>Takes a signed-in shopper. The review shows once an admin approves it.</summary>
    [HttpPost("{id}")]
    Task AddReview(int id, ProductReviewDto dto, CancellationToken cancellationToken) => default!;
}
