namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>
/// What the product page shows that the server doesn't have yet: the rating and the reviews, the specifications beyond
/// the category, delivery and returns, and what happens after Buy. Every product shows the same, from the ProductSample
/// texts of AppStrings. As your api gets one of them, read it from the product instead and delete its member here and
/// its texts; the markup reads nothing else of it.
/// </summary>
public partial class ProductPage
{
    private const double SampleRating = 4.7;

    private const int SampleReviewCount = 128;

    /// <summary>The percent of the reviews that gave 5, 4, 3, 2 and 1 stars.</summary>
    private static readonly int[] SampleRatingShares = [82, 12, 4, 1, 1];

    private string SampleStockNote => Localizer[nameof(AppStrings.ProductSampleStockNote)];

    private string SampleAfterBuyNote => Localizer[nameof(AppStrings.ProductSampleAfterBuyNote)];

    private ProductSpecification[] SampleSpecifications =>
    [
        new(Localizer[nameof(AppStrings.ProductSampleConditionLabel)], Localizer[nameof(AppStrings.ProductSampleCondition)]),
        new(Localizer[nameof(AppStrings.ProductSampleColorLabel)], Localizer[nameof(AppStrings.ProductSampleColor)]),
        new(Localizer[nameof(AppStrings.ProductSampleInteriorLabel)], Localizer[nameof(AppStrings.ProductSampleInterior)]),
        new(Localizer[nameof(AppStrings.ProductSampleTransmissionLabel)], Localizer[nameof(AppStrings.ProductSampleTransmission)]),
        new(Localizer[nameof(AppStrings.ProductSampleWarrantyLabel)], Localizer[nameof(AppStrings.ProductSampleWarranty)]),
        new(Localizer[nameof(AppStrings.ProductSampleRoadsideLabel)], Localizer[nameof(AppStrings.ProductSampleRoadside)])
    ];

    private ProductPolicy[] SampleDeliveryAndReturns =>
    [
        new(BitIconName.DeliveryTruck, Localizer[nameof(AppStrings.ProductSampleDeliveryTitle)], Localizer[nameof(AppStrings.ProductSampleDelivery)]),
        new(BitIconName.ReturnToSession, Localizer[nameof(AppStrings.ProductSampleReturnsTitle)], Localizer[nameof(AppStrings.ProductSampleReturns)]),
        new(BitIconName.Lock, Localizer[nameof(AppStrings.ProductSamplePaymentTitle)], Localizer[nameof(AppStrings.ProductSamplePayment)])
    ];

    private ProductReview[] SampleReviews =>
    [
        new(Localizer[nameof(AppStrings.ProductSampleReview1Author)], 5, Localizer[nameof(AppStrings.ProductSampleReview1When)],
            Localizer[nameof(AppStrings.ProductSampleReview1Title)], Localizer[nameof(AppStrings.ProductSampleReview1)]),
        new(Localizer[nameof(AppStrings.ProductSampleReview2Author)], 5, Localizer[nameof(AppStrings.ProductSampleReview2When)],
            Localizer[nameof(AppStrings.ProductSampleReview2Title)], Localizer[nameof(AppStrings.ProductSampleReview2)]),
        new(Localizer[nameof(AppStrings.ProductSampleReview3Author)], 4, Localizer[nameof(AppStrings.ProductSampleReview3When)],
            Localizer[nameof(AppStrings.ProductSampleReview3Title)], Localizer[nameof(AppStrings.ProductSampleReview3)])
    ];

    /// <param name="AsTyped">A name the store typed, which keeps the digits it was typed with in Persian too.</param>
    private sealed record ProductSpecification(string Label, string Value, bool AsTyped = false);

    private sealed record ProductPolicy(string IconName, string Title, string Text);

    private sealed record ProductReview(string Author, int Rating, string When, string Title, string Text);
}
