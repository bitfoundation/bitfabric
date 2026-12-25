using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Shared.Features.Dashboard;

public partial class ReviewsSummaryResponseDto
{
    /// <summary>Null while nobody has rated a product.</summary>
    public double? AverageRating { get; set; }

    public int RatingsCount { get; set; }

    public int ReviewsCount { get; set; }

    /// <summary>The reviews the store shows only once an admin approves them.</summary>
    public int PendingReviewsCount { get; set; }

    public List<LatestReviewDto> LatestReviews { get; set; } = [];
}

public partial class LatestReviewDto
{
    public Guid Id { get; set; }

    public Guid ProductId { get; set; }

    public string? ProductName { get; set; }

    public string? AuthorName { get; set; }

    public int Rating { get; set; }

    public string? Text { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    public ProductReviewStatus Status { get; set; }
}
