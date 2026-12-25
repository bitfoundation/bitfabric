//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>
/// More info at src/Server/Boilerplate.Server.Api/Features/Mappers.md
/// </summary>
[Mapper]
public static partial class ProductsMapper
{
    /// <summary>
    /// The averages and the counts are read with the product rather than kept on it: a database that moves a row's version
    /// with every write to it would refuse the save of an admin who has the form open each time somebody rates the product.
    /// </summary>
    public static partial IQueryable<ProductDto> Project(this IQueryable<Product> query);

    public static partial IQueryable<ProductReviewDto> Project(this IQueryable<ProductReview> query);

    // In reality, the utilization of [MapProperty] is unnecessary in this context.
    // This is because the 'Product' model already possesses a 'Category' property, and the 'Category' property, in turn,
    // includes a 'Name' property. By concatenating these properties, we naturally obtain 'CategoryName,'
    // thereby leveraging automatic functionality through mapperly conventions.
    // Nevertheless, we employ MapProperty in this instance to illustrate its usage
    [MapProperty(nameof(@Product.Category.Name), nameof(@ProductDto.CategoryName))]
    [MapPropertyFromSource(nameof(ProductDto.AverageRating), Use = nameof(GetAverageRating))]
    [MapPropertyFromSource(nameof(ProductDto.RatingsCount), Use = nameof(GetRatingsCount))]
    [MapPropertyFromSource(nameof(ProductDto.ReviewsCount), Use = nameof(GetReviewsCount))]
    [MapPropertyFromSource(nameof(ProductDto.Images), Use = nameof(GetImages))]
    [MapperIgnoreTarget(nameof(ProductDto.RatingCounts)), MapperIgnoreTarget(nameof(ProductDto.PendingReviewsCount))] // Only a product read on its own has them.
    private static partial ProductDto Map(this Product source);

    private static double? GetAverageRating(Product product) => product.Ratings.Average(rating => (double?)rating.Stars);

    private static int GetRatingsCount(Product product) => product.Ratings.Count();

    private static int GetReviewsCount(Product product) => product.Reviews.Count(review => review.Status == ProductReviewStatus.Approved);

    private static List<ProductImageDto> GetImages(Product product) => product.Images.OrderBy(image => image.Order).Select(image => new ProductImageDto { Id = image.Id, AltText = image.AltText }).ToList();

    //#if(module == "Admin")
    // The server allocates ShortId and CreatedOn (See ProductController.Create), and sets the pictures after checking them (See ProductController.SetImages).
    [MapperIgnoreSource(nameof(ProductDto.ShortId)), MapperIgnoreSource(nameof(ProductDto.CreatedOn)), MapperIgnoreSource(nameof(ProductDto.Images))]
    public static partial Product Map(this ProductDto source);

    [MapperIgnoreSource(nameof(ProductDto.ShortId)), MapperIgnoreSource(nameof(ProductDto.CreatedOn)), MapperIgnoreSource(nameof(ProductDto.Images))]
    public static partial void Patch(this ProductDto source, Product destination);
    //#endif
}
