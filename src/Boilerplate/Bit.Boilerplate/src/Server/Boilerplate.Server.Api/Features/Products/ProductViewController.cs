//+:cnd:noEmit
using Microsoft.AspNetCore.RateLimiting;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Server.Api.Features.Products;

[ApiVersion(1)]
[ApiController, Route("api/v{v:apiVersion}/[controller]/[action]")]
public partial class ProductViewController : AppControllerBase, IProductViewController
{
    //#if (database == "PostgreSQL" || database == "SqlServer")
    [AutoInject] private ProductEmbeddingService productEmbeddingService = default!;

    //#endif
    [AllowAnonymous]
    [HttpGet, EnableQuery(PageSize = 100), AppResponseCache(MaxAge = 60 * 5, UserAgnostic = true)]
    public IQueryable<ProductDto> Get()
    {
        return PublishedProducts.Project();
    }

    //#if (database == "PostgreSQL" || database == "SqlServer")
    /// <summary>
    /// The published products closest in meaning to <paramref name="searchQuery"/>, closest first, as <c>ProductController.SearchProducts</c>
    /// finds them for the admin panel. Limited, since anyone can call it and each call asks the embedding model.
    /// </summary>
    [AllowAnonymous]
    [HttpGet, EnableQuery(PageSize = 100, EnsureStableOrdering = false), AppResponseCache(MaxAge = 60 * 5, UserAgnostic = true), EnableRateLimiting(RateLimitOptionsExtensions.PRODUCT_SEARCH)]
    public async Task<IQueryable<ProductDto>> Search([FromQuery] string searchQuery, CancellationToken cancellationToken)
    {
        return (await productEmbeddingService.SearchProducts(searchQuery, cancellationToken)).Where(p => p.IsPublished).Project();
    }

    //#endif
    [AllowAnonymous]
    [HttpGet("{id}")]
    [AppResponseCache(SharedMaxAge = 3600 * 24 * 7, MaxAge = 60 * 5, UserAgnostic = true, CacheTagTemplate = ProductDto.CacheTagTemplate)]
    public async Task<ProductDto> Get(int id, CancellationToken cancellationToken)
    {
        var product = await Get().FirstOrDefaultAsync(t => t.ShortId == id, cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ProductCouldNotBeFound)]);

        var counts = await DbContext.ProductRatings
            .Where(rating => rating.ProductId == product.Id)
            .GroupBy(rating => rating.Stars)
            .Select(ratings => new { Stars = ratings.Key, Count = ratings.Count() })
            .ToDictionaryAsync(ratings => ratings.Stars, ratings => ratings.Count, cancellationToken);

        product.RatingCounts = [.. Enumerable.Range(1, 5).Select(stars => counts.GetValueOrDefault(stars))];

        return product;
    }

    // This method needs to be implemented based on the logic required in each business.
    // EnsureStableOrdering off: OData's stable order by key would replace the random one.
    [AllowAnonymous]
    [EnableQuery(PageSize = 100, EnsureStableOrdering = false), HttpGet("{id}"), AppResponseCache(MaxAge = 60 * 5, UserAgnostic = true, SharedCacheTag = ProductDto.OtherProductsCacheTag)]
    public IQueryable<ProductDto> GetSimilar(int id)
    {
        var similarProducts = Get()
                              //#if (database == "SqlServer")
                              //#if (IsInsideProjectTemplate == true)
                              /*
                              //#endif
                              .OrderBy(p => Guid.NewGuid()) // SQL Server works Random() out once for the whole query.
                              //#if (IsInsideProjectTemplate == true)
                              */
                              //#endif
                              //#else
                              .OrderBy(p => EF.Functions.Random())
                              //#endif
                              .Where(p => p.ShortId != id);

        return similarProducts;
    }

    // The nearest numbers first, so neighbors lead to each other rather than every page to the same ten.
    [AllowAnonymous]
    [EnableQuery(PageSize = 100, EnsureStableOrdering = false), HttpGet("{id}"), AppResponseCache(MaxAge = 60 * 5, UserAgnostic = true, SharedCacheTag = ProductDto.OtherProductsCacheTag)]
    public async Task<IQueryable<ProductDto>> GetSiblings(int id, CancellationToken cancellationToken)
    {
        var categoryId = await PublishedProducts
            .Where(p => p.ShortId == id)
            .Select(p => p.CategoryId)
            .FirstOrDefaultAsync(cancellationToken);

        var siblings = Get().Where(t => t.ShortId != id && t.CategoryId == categoryId).OrderBy(t => Math.Abs(t.ShortId - id));

        return siblings;
    }

    /// <summary>
    /// The categories a shopper browses by: those that hold a product, with how many. Anonymous, unlike
    /// CategoryController, which is for the people who run the store.
    /// </summary>
    [AllowAnonymous]
    [HttpGet, AppResponseCache(MaxAge = 60 * 5, UserAgnostic = true)]
    public async Task<List<CategoryDto>> GetCategories(CancellationToken cancellationToken)
    {
        return await DbContext.Categories
            .Where(c => c.Products.Any(p => p.IsPublished))
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Color = c.Color,
                Version = c.Version,
                ProductsCount = c.Products.Count(p => p.IsPublished),
                CoverImageId = DbContext.ProductImages
                    .Where(image => image.Order == 0 && image.Product!.CategoryId == c.Id && image.Product.IsPublished)
                    .OrderByDescending(image => image.Product!.IsFeatured)
                    .ThenByDescending(image => image.Product!.CreatedOn)
                    .Select(image => (Guid?)image.Id)
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);
    }

    [AllowAnonymous]
    [HttpGet("{id}")]
    [AppResponseCache(SharedMaxAge = 3600 * 24 * 7, MaxAge = 60 * 5, UserAgnostic = true, CacheTagTemplate = ProductDto.CacheTagTemplate)]
    public async Task<PagedResponse<ProductReviewDto>> GetReviews(int id, ODataQueryOptions<ProductReviewDto> odataQuery, CancellationToken cancellationToken)
    {
        return await DbContext.ProductReviews
            .Where(review => review.Status == ProductReviewStatus.Approved && review.Product!.ShortId == id && review.Product.IsPublished)
            .Project()
            .ToPagedResponse(odataQuery, cancellationToken);
    }

    [AllowAnonymous]
    [HttpPost("{id}"), EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task<ProductDto> Rate(int id, ProductRatingDto dto, CancellationToken cancellationToken)
    {
        await SetRating(await GetPublishedProductId(id, cancellationToken), dto.Stars, dto.VisitorId, cancellationToken);

        await DbContext.PurgeProductCacheOnceSaved([id], cancellationToken, isRating: true);

        await DbContext.SaveChangesAsync(cancellationToken);

        return await Get(id, cancellationToken);
    }

    [HttpPost("{id}/{visitorId}"), EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task<ProductDto> AddReview(int id, Guid visitorId, ProductReviewDto dto, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var productId = await GetPublishedProductId(id, cancellationToken);

        await SetRating(productId, dto.Rating, visitorId, cancellationToken);

        // Their earlier one goes rather than changes: an admin who approves the text they read must not approve another one sent since.
        DbContext.ProductReviews.RemoveRange(await DbContext.ProductReviews.Where(review => review.ProductId == productId && review.UserId == userId).ToArrayAsync(cancellationToken));

        await DbContext.ProductReviews.AddAsync(new()
        {
            ProductId = productId,
            UserId = userId,
            AuthorName = await DbContext.Users.Where(user => user.Id == userId).Select(user => user.FullName).FirstOrDefaultAsync(cancellationToken),
            Rating = dto.Rating,
            Text = dto.Text,
            Status = ProductReviewStatus.Pending,
            CreatedOn = TimeProvider.GetUtcNow()
        }, cancellationToken);

        await DbContext.PurgeProductCacheOnceSaved([id], cancellationToken, isRating: true);

        await DbContext.SaveChangesAsync(cancellationToken);

        return await Get(id, cancellationToken);
    }

    private IQueryable<Product> PublishedProducts => DbContext.Products.Where(p => p.IsPublished);

    private async Task<Guid> GetPublishedProductId(int shortId, CancellationToken cancellationToken)
    {
        return await PublishedProducts.Where(p => p.ShortId == shortId).Select(p => (Guid?)p.Id).FirstOrDefaultAsync(cancellationToken)
            ?? throw new ResourceNotFoundException(Localizer[nameof(AppStrings.ProductCouldNotBeFound)]);
    }

    private async Task SetRating(Guid productId, int stars, Guid visitorId, CancellationToken cancellationToken)
    {
        var userId = User.IsAuthenticated() ? User.GetUserId() : (Guid?)null;

        // What they gave on this device before signing in becomes theirs, so a shopper counts once.
        var ratings = await DbContext.ProductRatings
            .Where(rating => rating.ProductId == productId && ((rating.UserId == null && rating.RaterId == visitorId) || (userId != null && rating.UserId == userId)))
            .ToListAsync(cancellationToken);

        var rating = ratings.Find(rating => rating.UserId is not null) ?? ratings.FirstOrDefault();

        DbContext.ProductRatings.RemoveRange(ratings.Where(other => other != rating));

        if (rating is null)
        {
            rating = new() { ProductId = productId, CreatedOn = TimeProvider.GetUtcNow() };
            await DbContext.ProductRatings.AddAsync(rating, cancellationToken);
        }

        rating.Stars = stars;
        rating.UserId = userId;
        rating.RaterId = userId ?? visitorId;
    }
}
