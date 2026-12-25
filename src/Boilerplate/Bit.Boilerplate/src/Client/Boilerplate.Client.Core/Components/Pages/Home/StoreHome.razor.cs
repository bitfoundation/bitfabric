//+:cnd:noEmit
namespace Boilerplate.Client.Core.Components.Pages.Home;

/// <summary>The Sales module's part of the home page: the store.</summary>
public partial class StoreHome
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    /// <summary>Read as text, so an address with a broken id opens the whole store rather than failing.</summary>
    [SupplyParameterFromQuery(Name = HomePage.CategoryQueryKey)] private string? CategoryInUrl { get; set; }

    [SupplyParameterFromQuery(Name = HomePage.SearchQueryKey)] private string? SearchInUrl { get; set; }

    [SupplyParameterFromQuery(Name = HomePage.SortQueryKey)] private string? SortInUrl { get; set; }

    private ProductsSection productsSection = default!;

    /// <summary>What the search box holds, typed but not yet searched for.</summary>
    private string? searchText;

    private string? searchTextFromAddress;

    private Guid? CategoryId => Guid.TryParse(CategoryInUrl, out var categoryId) ? categoryId : null;

    /// <summary>What the products below are searched for.</summary>
    private string? AppliedSearchText => string.IsNullOrWhiteSpace(SearchInUrl) ? null : SearchInUrl.Trim();

    private ProductsSort Sort => Enum.TryParse<ProductsSort>(SortInUrl, ignoreCase: true, out var sort) && Enum.IsDefined(sort) ? sort : ProductsSort.Newest;

    private (string IconName, string Title, string Text)[] Promises =>
    [
        (BitIconName.DeliveryTruck, Localizer[nameof(AppStrings.StorePromiseDelivery)], Localizer[nameof(AppStrings.StorePromiseDeliveryText)]),
        (BitIconName.ReturnToSession, Localizer[nameof(AppStrings.StorePromiseReturns)], Localizer[nameof(AppStrings.StorePromiseReturnsText)]),
        (BitIconName.Headset, Localizer[nameof(AppStrings.StorePromiseSupport)], Localizer[nameof(AppStrings.StorePromiseSupportText)])
    ];

    private (string Title, string Text, string? Href)[] BitFabricPoints =>
    [
        (Localizer[nameof(AppStrings.StartYourOwn)], Localizer[nameof(AppStrings.StartYourOwnMessage)], null),
        (Localizer[nameof(AppStrings.WorksWithYourAIAgent)], Localizer[nameof(AppStrings.WorksWithYourAIAgentMessage)], "https://bitfabric.co/for"),
        (Localizer[nameof(AppStrings.YoursFromTheStart)], Localizer[nameof(AppStrings.YoursFromTheStartMessage)], "https://bitfabric.co")
    ];

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // The box shows what an address searched for, and is left as it is while the shopper types.
        if (AppliedSearchText != searchTextFromAddress)
        {
            searchText = searchTextFromAddress = AppliedSearchText;
        }
    }

    private void Search(string? text)
    {
        var search = string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        // A search from the top of the page is for the whole store; the categories narrow its results down after.
        ShowInAddress(search is null ? CategoryId : null, search, Sort);
    }

    private void ClearSearch() => Search(null);

    /// <summary>In place of the current entry, so Back leaves the store rather than stepping through every category picked.</summary>
    private void ShowInAddress(Guid? categoryId, string? search, ProductsSort sort)
    {
        NavigationManager.NavigateTo(NavigationManager.GetUriWithQueryParameters(new Dictionary<string, object?>
        {
            [HomePage.CategoryQueryKey] = categoryId,
            [HomePage.SearchQueryKey] = search,
            [HomePage.SortQueryKey] = sort is ProductsSort.Newest ? null : sort.ToString().ToLowerInvariant()
        }), replace: true);
    }

    private Task ShopNow() => productsSection.ScrollIntoView();
    //#if (signalR == true)

    /// <summary>The AI chat takes what the box holds, or a sample question of its own when it's empty.</summary>
    private void AskAiAssistant()
    {
        PubSubService.Publish(ClientAppMessages.SEARCH_PRODUCTS, searchText);
    }
    //#endif
}
