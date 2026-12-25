//+:cnd:noEmit
using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Client.Core.Components.Pages.Home;

/// <summary>
/// The store's products, a page more as the shopper scrolls, narrowed down by a category they pick and by what they searched
/// for, in the order they choose. All three come from the page and go back to it, which keeps them in the address.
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

    [Parameter] public ProductsSort Sort { get; set; }

    [Parameter] public EventCallback<ProductsSort> SortChanged { get; set; }

    private bool categoriesFailed;
    private ElementReference sectionRef;
    private List<CategoryDto>? categories;
    private List<BitDropdownItem<ProductsSort>> sorts = [];
    private BitInfiniteScrolling<ProductDto>? productsList;
    private string? loadedSearchText;
    private Guid? loadedCategoryId;
    private ProductsSort loadedSort;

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

    private string EmptyText => string.IsNullOrEmpty(SearchText)
        ? Localizer[nameof(AppStrings.NoProductsToShow)]
        : Localizer[nameof(AppStrings.StoreNoSearchResults), SearchText];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        loadedSort = Sort;
        loadedSearchText = SearchText;
        loadedCategoryId = CategoryId;

        sorts =
        [
            new() { Value = ProductsSort.Newest, Text = Localizer[nameof(AppStrings.StoreNewestFirst)] },
            new() { Value = ProductsSort.Cheapest, Text = Localizer[nameof(AppStrings.StoreLowestPriceFirst)] },
            new() { Value = ProductsSort.MostExpensive, Text = Localizer[nameof(AppStrings.StoreHighestPriceFirst)] },
            new() { Value = ProductsSort.BestRated, Text = Localizer[nameof(AppStrings.StoreBestRatedFirst)] }
        ];

        await LoadCategories();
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

        if (SearchText == loadedSearchText && CategoryId == loadedCategoryId && Sort == loadedSort) return;

        // The results are further down than the search box; a search cleared or a category picked leaves the shopper where they are.
        var isNewSearch = SearchText != loadedSearchText && string.IsNullOrEmpty(SearchText) is false;

        loadedSort = Sort;
        loadedSearchText = SearchText;
        loadedCategoryId = CategoryId;

        // Rather than the list's ResetKey, which leaves a first page still on its way to the old category or search.
        var loading = productsList?.RefreshDataAsync() ?? Task.CompletedTask;

        if (isNewSearch)
        {
            await ScrollIntoView();
        }

        await loading;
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
            categoriesFailed = true;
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

    private async ValueTask<IEnumerable<ProductDto>> LoadProducts(BitInfiniteScrollingItemsProviderRequest request)
    {
        var query = new ODataQuery
        {
            Top = request.Count,
            Skip = request.Skip,
            // By the number last, so products that tie keep their places from one page to the next.
            OrderBy = Sort switch
            {
                ProductsSort.Cheapest => $"{nameof(ProductDto.Price)},{nameof(ProductDto.ShortId)}",
                ProductsSort.MostExpensive => $"{nameof(ProductDto.Price)} desc,{nameof(ProductDto.ShortId)}",
                // PostgreSQL would put the products nobody rated first, since their average is null.
                ProductsSort.BestRated => $"{nameof(ProductDto.RatingsCount)} gt 0 desc,{nameof(ProductDto.AverageRating)} desc,{nameof(ProductDto.ShortId)}",
                _ => $"{nameof(ProductDto.CreatedOn)} desc,{nameof(ProductDto.ShortId)}"
            }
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

        return await productViewController.WithQuery(query).Get(request.CancellationToken);
    }

    /// <summary>The list says so in its place and offers Try again.</summary>
    private void HandleLoadError(Exception exp) => ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);

    private Task TryAgain() => productsList!.LoadMoreAsync();
    //#if (signalR == true)

    private void AskAiAssistant()
    {
        PubSubService.Publish(ClientAppMessages.SEARCH_PRODUCTS, SearchText);
    }
    //#endif
}
