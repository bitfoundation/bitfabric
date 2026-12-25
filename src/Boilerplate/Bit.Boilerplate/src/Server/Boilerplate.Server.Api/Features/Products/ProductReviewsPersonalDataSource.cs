using System.Text.Json.Nodes;
using Boilerplate.Server.Api.Features.PersonalData;

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>What the user thinks of the products: the stars they gave and the reviews they wrote, in every tenant.</summary>
public partial class ProductReviewsPersonalDataSource : IPersonalDataSource
{
    [AutoInject] private AppDbContext dbContext = default!;
    [AutoInject] private ResponseCacheService responseCacheService = default!;

    /// <summary>Read by <see cref="PrepareErase"/>, because the rows that name these products go with the account.</summary>
    private int[] productsToPurge = [];

    public string Key => "productReviews";

    public int Order => 55;

    public string Purpose => "Showing other shoppers how many stars you gave a product, counted with everyone else's, and the reviews you wrote, under your name, once the store approves them.";

    public string Retention => "For as long as the account and the product exist.";

    public string? Notes => "Stars you gave without being signed in are not listed here: they are stored under a random identifier your device made, with nothing recording who you are.";

    public PersonalDataErasure Erasure => PersonalDataErasure.CascadeFromUser;

    public async Task<JsonNode?> Export(Guid userId, CancellationToken cancellationToken)
    {
        var ratings = await dbContext.ProductRatings
            .IgnoreQueryFilters()
            .Where(rating => rating.UserId == userId)
            .OrderBy(rating => rating.CreatedOn)
            .Select(rating => new { Product = rating.Product!.Name, rating.Stars, rating.CreatedOn })
            .ToArrayAsync(cancellationToken);

        var reviews = await dbContext.ProductReviews
            .IgnoreQueryFilters()
            .Where(review => review.UserId == userId)
            .OrderBy(review => review.CreatedOn)
            .Select(review => new { Product = review.Product!.Name, review.AuthorName, review.Rating, review.Text, review.Status, review.CreatedOn })
            .ToArrayAsync(cancellationToken);

        return JsonSerializer.SerializeToNode(new { ratings, reviews }, IPersonalDataSource.SerializerOptions);
    }

    public async Task PrepareErase(PersonalDataErasureContext context, CancellationToken cancellationToken)
    {
        // A review takes a rating, so these are the products of both.
        productsToPurge = await dbContext.ProductRatings
            .IgnoreQueryFilters()
            .Where(rating => rating.UserId == context.UserId)
            .Select(rating => rating.Product!.ShortId)
            .ToArrayAsync(cancellationToken);
    }

    /// <summary>The store's cached pages would keep showing the reviews of an account that is gone.</summary>
    public async Task ErasePublished(PersonalDataErasureContext context, CancellationToken cancellationToken)
    {
        foreach (var shortId in productsToPurge)
        {
            await responseCacheService.PurgeProductCache(shortId);
        }
    }
}
