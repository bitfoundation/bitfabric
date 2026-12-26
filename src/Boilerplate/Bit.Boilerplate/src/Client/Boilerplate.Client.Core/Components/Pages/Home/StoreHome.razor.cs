//+:cnd:noEmit
//#if (multitenant == true && signalR == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Client.Core.Components.Pages.Home;

/// <summary>The Sales module's part of the home page: the store.</summary>
public partial class StoreHome
{
    [CascadingParameter] public BitDir? CurrentDir { get; set; }

    //#if (signalR == true)
    //#if (multitenant == true)
    [CascadingParameter] public TenantProfileDto? TenantProfile { get; set; }

    //#endif
    [AutoInject] private ClientCoreSettings settings = default!;

    private string AssistantName =>
        //#if (multitenant == true)
        TenantProfile?.AssistantName ??
        //#endif
        settings.AssistantName;

    //#endif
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
        (BitIconName.Headset, Localizer[nameof(AppStrings.StorePromiseSupport)], SupportPromise)
    ];

    private string SupportPromise =>
        //#if (signalR == true)
        Localizer[nameof(AppStrings.StorePromiseAssistantText), AssistantName];
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    Localizer[nameof(AppStrings.StorePromiseSupportText)];
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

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

    private async Task Search(string? text)
    {
        var search = string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        //#if ((database == "PostgreSQL" || database == "SqlServer") && signalR == true)
        // The assistant finds products by what they are for, not only by the words they are described with.
        if (search is not null && await CanAskAiAssistant())
        {
            // The box has to render the typed text first: on WebAssembly it would otherwise see no change, and keep showing it.
            await Task.Yield();
            searchText = null;
            PubSubService.Publish(ClientAppMessages.SEARCH_PRODUCTS, search);
            return;
        }

        //#endif
        // A search from the top of the page is for the whole store; the categories narrow its results down after.
        ShowInAddress(search is null ? CategoryId : null, search, Sort);
    }

    private Task ClearSearch() => Search(null);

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

    /// <summary>The AI chat takes what the box holds, and only opens when it's empty.</summary>
    private void AskAiAssistant()
    {
        PubSubService.Publish(ClientAppMessages.SEARCH_PRODUCTS, searchText);
    }
    //#if (database == "PostgreSQL" || database == "SqlServer")

    private async Task<bool> CanAskAiAssistant()
    {
        //#if (multitenant == true)
        return TenantProfile is not null && TenantProfile.FeatureSwitches.AiChat.Allows((await AuthenticationStateTask).User);
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        return FeatureSwitches.AiChat.Allows((await AuthenticationStateTask).User);
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
    }
    //#endif
    //#endif
}
