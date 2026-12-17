//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Client.Core.Components.Pages.Home;

/// <summary>
/// The store's products: a page at a time, by name, narrowed down by a category the shopper picks and by what they
/// searched for. Both come from the page and go back to it, which keeps them in the address.
/// </summary>
public partial class ProductsSection
{
    /// <summary>Divides by the two, three and four columns the grid has on a phone, a tablet and a desktop.</summary>
    public const int PageSize = 12;

    [AutoInject] private IProductViewController productViewController = default!;

    /// <summary>What the products are searched for: words of their name or of their category's.</summary>
    [Parameter] public string? SearchText { get; set; }

    [Parameter] public EventCallback<string?> SearchTextChanged { get; set; }

    [Parameter] public Guid? CategoryId { get; set; }

    [Parameter] public EventCallback<Guid?> CategoryIdChanged { get; set; }

    private ElementReference sectionRef;
    private List<CategoryDto>? categories;
    private List<ProductDto>? products;
    private bool isLoading;
    private bool loadFailed;
    private bool hasMore;
    private string? loadedSearchText;
    private Guid? loadedCategoryId;
    private CancellationTokenSource? loadCts;

    private CategoryDto? SelectedCategory => categories?.FirstOrDefault(c => c.Id == CategoryId);

    /// <summary>A category's name waits for the categories, rather than reading "All products" over its products until they come.</summary>
    private string? Title => string.IsNullOrEmpty(SearchText) is false
        ? Localizer[nameof(AppStrings.StoreSearchResults), SearchText]
        : SelectedCategory?.Name ?? (CategoryId is not null && categories is null ? null : Localizer[nameof(AppStrings.StoreAllProducts)]);

    private bool TitleIsCategoryName => string.IsNullOrEmpty(SearchText) && SelectedCategory is not null;

    /// <summary>How many products the shopper is looking at, which the categories tell while nothing is searched for.</summary>
    private string? CountText
    {
        get
        {
            if (categories is null || string.IsNullOrEmpty(SearchText) is false) return null;

            var count = SelectedCategory?.ProductsCount ?? categories.Sum(c => c.ProductsCount);

            return count is 1 ? Localizer[nameof(AppStrings.StoreOneProduct)] : Localizer[nameof(AppStrings.StoreProductsCount), count];
        }
    }

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        loadedSearchText = SearchText;
        loadedCategoryId = CategoryId;

        await Task.WhenAll(LoadCategories(), LoadMore());
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        // An address with a category or a search in it, such as a product page's link to its category, is for the products.
        if (CategoryId is not null || string.IsNullOrEmpty(SearchText) is false)
        {
            await ScrollIntoView(smoothly: false);
        }
    }

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (SearchText == loadedSearchText && CategoryId == loadedCategoryId) return;

        // The results are further down than the search box; a search cleared or a category picked leaves the shopper where they are.
        var isNewSearch = SearchText != loadedSearchText && string.IsNullOrEmpty(SearchText) is false;

        loadedSearchText = SearchText;
        loadedCategoryId = CategoryId;

        await Reload(scrollIntoView: isNewSearch);
    }

    public async Task ScrollIntoView(bool smoothly = true)
    {
        await sectionRef.ScrollIntoView(new ScrollIntoViewOptions
        {
            Behavior = smoothly ? ScrollBehavior.Smooth : ScrollBehavior.Instant,
            Block = ScrollLogicalPosition.Start
        });
    }

    private async Task LoadCategories()
    {
        try
        {
            categories = await productViewController.GetCategories(CurrentCancellationToken);
        }
        catch (Exception exp)
        {
            // The products still show without them, only not by category.
            ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);
        }
    }

    private async Task SelectCategory(CategoryDto? category)
    {
        if (category?.Id == CategoryId) return;

        await CategoryIdChanged.InvokeAsync(category?.Id);
    }

    private async Task ClearSearch()
    {
        await SearchTextChanged.InvokeAsync(null);
    }

    private async Task Reload(bool scrollIntoView)
    {
        products = null;
        hasMore = false;

        var loading = LoadMore();

        if (scrollIntoView)
        {
            StateHasChanged();
            await ScrollIntoView();
        }

        await loading;
    }

    /// <summary>
    /// The next page, after the ones already shown. A newer load - another category or another search - cancels this one,
    /// so an older answer arriving late never replaces the newer.
    /// </summary>
    private async Task LoadMore()
    {
        loadCts?.Cancel();
        loadCts?.Dispose();
        loadCts = CancellationTokenSource.CreateLinkedTokenSource(CurrentCancellationToken);
        var cancellationToken = loadCts.Token;

        isLoading = true;
        loadFailed = false;

        try
        {
            var query = new ODataQuery
            {
                Top = PageSize,
                Skip = products?.Count ?? 0,
                OrderBy = nameof(ProductDto.Name)
            };

            if (CategoryId is not null)
            {
                query.AndFilter = $"{nameof(ProductDto.CategoryId)} eq {CategoryId}";
            }

            if (string.IsNullOrWhiteSpace(SearchText) is false)
            {
                var text = SearchText.Trim().ToLowerInvariant().Replace("'", "''");
                query.AndFilter = $"contains(tolower({nameof(ProductDto.Name)}),'{text}') or contains(tolower({nameof(ProductDto.CategoryName)}),'{text}')";
            }

            var page = await productViewController.WithQuery(query).Get(cancellationToken);

            if (cancellationToken.IsCancellationRequested) return;

            products = [.. products ?? [], .. page];
            hasMore = page.Count == PageSize;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception exp)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);
        }
        finally
        {
            if (cancellationToken.IsCancellationRequested is false)
            {
                isLoading = false;
            }
        }
    }
    //#if (signalR == true)

    private void AskAiAssistant()
    {
        PubSubService.Publish(ClientAppMessages.SEARCH_PRODUCTS, SearchText);
    }
    //#endif

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        await base.DisposeAsync(disposing);

        if (disposing)
        {
            loadCts?.Cancel();
            loadCts?.Dispose();
        }
    }
}
