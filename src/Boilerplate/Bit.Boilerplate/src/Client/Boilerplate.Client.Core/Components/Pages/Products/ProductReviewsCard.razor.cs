using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages.Products;

public partial class ProductReviewsCard
{
    /// <summary>What the form's own link to the reviews opens.</summary>
    public const string ElementId = "product-reviews";

    private const int PageSize = 6;

    [AutoInject] private IProductController productController = default!;

    [Parameter, EditorRequired] public ProductDto Product { get; set; } = default!;

    /// <summary>One more review was approved or rejected, which <see cref="ProductDto.PendingReviewsCount"/> already counts.</summary>
    [Parameter] public EventCallback OnAnswered { get; set; }

    private int totalCount;
    private bool loadFailed;
    private List<ProductReviewDto>? reviews;
    private ProductReviewStatus status = ProductReviewStatus.Pending;

    private string EmptyText => status switch
    {
        ProductReviewStatus.Pending => Localizer[nameof(AppStrings.ProductNoWaitingReviews)],
        ProductReviewStatus.Approved => Localizer[nameof(AppStrings.ProductNoApprovedReviews)],
        _ => Localizer[nameof(AppStrings.ProductNoRejectedReviews)]
    };

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (Product.PendingReviewsCount is 0)
        {
            status = ProductReviewStatus.Approved;
        }

        await Load();
    }

    private async Task Show(ProductReviewStatus newStatus)
    {
        status = newStatus;

        await Load();
    }

    private async Task Load()
    {
        reviews = null;
        loadFailed = false;
        StateHasChanged();

        var shownStatus = status;

        try
        {
            var page = await LoadPage(skip: 0);

            // Another tab was opened before this one's reviews came.
            if (shownStatus != status) return;

            reviews = [.. page.Items];
            totalCount = (int)page.TotalCount;
        }
        catch (Exception exp)
        {
            if (shownStatus != status) return;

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

    private Task<PagedResponse<ProductReviewDto>> LoadPage(int skip) => productController
        .WithQuery(new ODataQuery
        {
            Top = PageSize,
            Skip = skip,
            OrderBy = $"{nameof(ProductReviewDto.CreatedOn)} desc",
            Filter = $"{nameof(ProductReviewDto.Status)} eq '{status}'"
        })
        .GetReviews(Product.Id, CurrentCancellationToken);

    private async Task Answer(ProductReviewDto review, ProductReviewStatus answer)
    {
        await productController.SetReviewStatus(review.Id, answer, CurrentCancellationToken);

        if (review.Status is ProductReviewStatus.Pending)
        {
            Product.PendingReviewsCount--;
        }

        reviews!.Remove(review);
        totalCount--;

        await OnAnswered.InvokeAsync();

        // The next ones take the place of those answered.
        if (reviews.Count is 0 && totalCount > 0)
        {
            await Load();
        }

        SnackBarService.Success(answer is ProductReviewStatus.Approved ? Localizer[nameof(AppStrings.ProductReviewApprovedMessage)] : Localizer[nameof(AppStrings.ProductReviewRejectedMessage)]);
    }
}
