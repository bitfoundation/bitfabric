using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages;

/// <summary>
/// What shoppers think of a product: its ratings, which anybody may add to, and the reviews the store approved, which take
/// signing in to write.
/// </summary>
public partial class ProductReviews
{
    public const string ElementId = "reviews";

    private const string VisitorIdStorageKey = "visitor-id";

    private const int PageSize = 4;

    [AutoInject] private SignInModalService signInModalService = default!;
    [AutoInject] private IProductViewController productViewController = default!;

    [Parameter, EditorRequired] public ProductDto Product { get; set; } = default!;

    /// <summary>With the product as it is once this shopper's rating counts.</summary>
    [Parameter] public EventCallback<ProductDto> OnRated { get; set; }

    private int givenRating;
    private int savedRating;
    private bool isRating;
    private bool loadFailed;
    private int totalCount;
    private List<ProductReviewDto>? reviews;

    private bool isWriting;
    private bool isSending;
    private bool reviewSent;
    private ProductReviewDto newReview = new();
    private AppDataAnnotationsValidator? validatorRef;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await Load();
    }

    private async Task Load()
    {
        reviews = null;
        loadFailed = false;

        try
        {
            var page = await LoadPage(skip: 0);
            reviews = [.. page.Items];
            totalCount = (int)page.TotalCount;
        }
        catch (Exception exp)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);
        }
    }

    private async Task LoadMore()
    {
        var page = await LoadPage(reviews!.Count);

        reviews.AddRange(page.Items.Where(review => reviews.All(shown => shown.Id != review.Id)));
        totalCount = (int)page.TotalCount;
    }

    private Task<PagedResponse<ProductReviewDto>> LoadPage(int skip) => productViewController
        .WithQuery(new ODataQuery { Top = PageSize, Skip = skip, OrderBy = $"{nameof(ProductReviewDto.CreatedOn)} desc" })
        .GetReviews(Product.ShortId, CurrentCancellationToken);

    private async Task Rate(int stars)
    {
        givenRating = stars;

        if (isRating) return; // An arrow key passes each star on its way: the last one is sent once the one before it is saved.

        isRating = true;

        try
        {
            while (savedRating != givenRating)
            {
                stars = givenRating;
                await OnRated.InvokeAsync(await productViewController.Rate(Product.ShortId, new() { Stars = stars, VisitorId = await GetVisitorId() }, CurrentCancellationToken));
                savedRating = stars;
            }
        }
        catch
        {
            givenRating = savedRating;
            throw;
        }
        finally
        {
            isRating = false;
        }
    }

    private async Task Write()
    {
        if ((await AuthenticationStateTask).User.IsAuthenticated() is false && await signInModalService.SignIn() is false) return;

        newReview = new() { Rating = givenRating };
        isWriting = true;
    }

    private async Task Send()
    {
        if (isSending) return;

        isSending = true;

        try
        {
            await productViewController.AddReview(Product.ShortId, await GetVisitorId(), newReview, CurrentCancellationToken);

            isWriting = false;
            reviewSent = true;
            givenRating = savedRating = newReview.Rating;
        }
        catch (ResourceValidationException exp)
        {
            validatorRef?.DisplayErrors(exp);
        }
        finally
        {
            isSending = false;
        }
    }

    /// <summary>A random id this device keeps, so rating again without signing in changes the rating rather than adding one.</summary>
    private async Task<Guid> GetVisitorId()
    {
        if (Guid.TryParse(await StorageService.GetItem(VisitorIdStorageKey), out var visitorId) is false)
        {
            visitorId = Guid.NewGuid();
            await StorageService.SetItem(VisitorIdStorageKey, visitorId.ToString());
        }

        return visitorId;
    }

    private static string FormatRating(double rating) => rating.ToString("0.0", CultureInfo.CurrentCulture);

    private string GetRatingAriaLabel(double rating, double max) => Localizer[nameof(AppStrings.ProductRatingAriaLabel), FormatRating(rating), max];
}
