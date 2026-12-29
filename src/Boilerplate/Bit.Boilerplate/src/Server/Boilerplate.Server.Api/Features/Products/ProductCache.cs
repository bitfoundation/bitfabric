using Boilerplate.Shared.Features.Products;
using Boilerplate.Server.Shared.Infrastructure.Services;

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>The cached responses that show a product, by the tags they are purged by.</summary>
public static class ProductCache
{
    /// <summary>What lists products. The apis come first, because the pages are rendered from them.</summary>
    private static readonly string[] catalogPaths = ["/api/v1/ProductView/Get", "/api/v1/ProductView/GetCategories", "/products.xml", "/"];

    /// <summary>
    /// The tags of everything that shows these products: one for each, and those of the pages and apis that list products.
    /// A tag names no host, so one purge clears every tenant's copy.
    /// </summary>
    /// <param name="isRating">Ratings come at any rate, so one leaves the pages of the other products as they are.</param>
    public static string[] CreateTags(int[] shortIds, bool isRating = false) =>
    [
        .. catalogPaths.Select(AppResponseCachePolicy.CreateCacheTag),
        .. isRating ? Array.Empty<string>() : [ProductDto.OtherProductsCacheTag],
        .. shortIds.Select(shortId => ProductDto.CacheTagTemplate.Replace("{id}", shortId.ToString(CultureInfo.InvariantCulture)).ToLowerInvariant())
    ];

    /// <summary>
    /// Leaves the purge to <see cref="CachePurgeJobRunner"/>, in the same save as the change, so neither happens without the
    /// other. A product that is only being created needs no id, since nothing shows it by its own address yet.
    /// </summary>
    public static async Task PurgeProductCacheOnceSaved(this AppDbContext dbContext, int[] shortIds, CancellationToken cancellationToken, bool isRating = false)
    {
        await dbContext.PendingCachePurges.AddRangeAsync(CreateTags(shortIds, isRating).Select(tag => new PendingCachePurge { Tag = tag }), cancellationToken);
    }
}
