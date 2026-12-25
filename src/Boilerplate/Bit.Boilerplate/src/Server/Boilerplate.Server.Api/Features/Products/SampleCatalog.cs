//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Boilerplate.Server.Api.Features.Categories;

namespace Boilerplate.Server.Api.Features.Products;

/// <summary>
/// The products a new database starts with, with their ratings and reviews. Every id and date is fixed, so the model is
/// the same on every run.
/// </summary>
public static partial class SampleCatalog
{
    private const int FirstShortId = 10_001;

    /// <summary>What the <c>ProductShortId</c> sequence starts from, past the products here.</summary>
    public const int NextShortId = 10_061;

    private static readonly DateTimeOffset newestCreatedOn = new(2026, 10, 31, 9, 0, 0, TimeSpan.Zero);

    /// <summary>The products whose last review still waits for an admin.</summary>
    private static readonly int[] withPendingReview = [10_001, 10_006, 10_018, 10_041, 10_046];

    private static readonly string[] authors =
    [
        "Emma Fischer", "Liam de Vries", "Sofia Rossi", "Noah Lindqvist", "Maya Patel", "Lucas Moreau", "Hannah Berg", "Omar Haddad",
        "Chloe Martin", "Daniel Novak", "Leila Karimi", "Oscar Nielsen", "Grace Chen", "Mateo Alvarez", "Ines Costa", "Jonas Weber",
        "Priya Nair", "Tom Baker", "Freja Holm", "Yusuf Demir", "Elena Popova", "Max Jansen", "Aisha Khan"
    ];

    /// <summary>The stars of those who rated a product without writing about it.</summary>
    private static readonly int[] otherStars = [5, 4, 5, 5, 3, 4, 5, 5, 2, 5, 4];

    private static Item[] Items =>
    [
        .. willow,
        //#if (multitenant == true)
        .. summit
        //#endif
    ];

    public static IEnumerable<Category> Categories => Items.Select(item => item.Category).Distinct();

    public static IEnumerable<Product> Products => Items.Select((item, index) => new Product
    {
        Id = IdOf(ShortIdOf(index), kind: 1),
        ShortId = ShortIdOf(index),
        Name = item.Name,
        Summary = item.Summary,
        Price = item.Price,
        PreviousPrice = item.PreviousPrice,
        CurrencyIso = "USD",
        CurrencySymbol = "$",
        DescriptionHTML = string.Concat(item.Description.Select(paragraph => $"<p>{paragraph}</p>")),
        DescriptionText = string.Join('\n', item.Description),
        Highlights = [.. item.Highlights],
        Specifications = [.. item.Specifications.Select(row => new ProductSpecificationDto { Name = row.Name, Value = row.Value })],
        StockQuantity = item.Stock,
        DeliveryDays = item.Price < 60 ? 2 : 3,
        ReturnDays = 30,
        WarrantyMonths = item.Price < 60 ? null : 24,
        IsPublished = true,
        IsFeatured = item.IsFeatured,
        CategoryId = item.Category.Id,
        CreatedOn = CreatedOnOf(index),
        Version = 1,
        //#if (multitenant == true)
        TenantId = item.Category.TenantId
        //#endif
    });

    public static IEnumerable<ProductRating> Ratings => Items.SelectMany((item, index) =>
    {
        var shortId = ShortIdOf(index);

        int[] stars = [.. item.Reviews.Select(review => review.Stars), .. Enumerable.Range(0, 3 + (shortId % 5)).Select(number => otherStars[((shortId * 3) + number) % otherStars.Length])];

        return stars.Select((given, number) => new ProductRating
        {
            Id = IdOf(shortId, kind: 2, number + 1),
            RaterId = IdOf(shortId, kind: 2, number + 1),
            ProductId = IdOf(shortId, kind: 1),
            Stars = given,
            CreatedOn = CreatedOnOf(index).AddDays((number + 1) * 4),
            //#if (multitenant == true)
            TenantId = item.Category.TenantId
            //#endif
        });
    });

    public static IEnumerable<ProductReview> Reviews => Items.SelectMany((item, index) => item.Reviews.Select((review, number) => new ProductReview
    {
        Id = IdOf(ShortIdOf(index), kind: 3, number + 1),
        ProductId = IdOf(ShortIdOf(index), kind: 1),
        AuthorName = authors[((index * item.Reviews.Length) + number) % authors.Length],
        Rating = review.Stars,
        Text = review.Text,
        Status = number == item.Reviews.Length - 1 && withPendingReview.Contains(ShortIdOf(index)) ? ProductReviewStatus.Pending : ProductReviewStatus.Approved,
        CreatedOn = CreatedOnOf(index).AddDays((number + 1) * 4),
        //#if (multitenant == true)
        TenantId = item.Category.TenantId
        //#endif
    }));

    private static int ShortIdOf(int index) => FirstShortId + index;

    private static DateTimeOffset CreatedOnOf(int index) => newestCreatedOn.AddHours(-36 * index);

    private static Guid IdOf(int shortId, short kind, int number = 0) => new(shortId, kind, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, (byte)number);

    private record Item(string Name, Category Category, decimal Price, string Summary)
    {
        public decimal? PreviousPrice { get; init; }

        public required int Stock { get; init; }

        public bool IsFeatured { get; init; }

        /// <summary>By paragraph.</summary>
        public required string[] Description { get; init; }

        public required string[] Highlights { get; init; }

        public required (string Name, string Value)[] Specifications { get; init; }

        public required (int Stars, string Text)[] Reviews { get; init; }
    }
}
