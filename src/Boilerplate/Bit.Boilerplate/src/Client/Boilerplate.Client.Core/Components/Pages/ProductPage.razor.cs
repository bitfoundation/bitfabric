//+:cnd:noEmit
using System.Text.Json.Nodes;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Client.Core.Components.Pages.Home;

namespace Boilerplate.Client.Core.Components.Pages;

public partial class ProductPage
{
    /// <summary>
    /// <inheritdoc cref="ProductDto.ShortId"/>
    /// </summary>
    [Parameter] public int Id { get; set; }


    [AutoInject] private IProductViewController productViewController = default!;


    private int loadedId;
    private bool loadFailed;
    private ProductDto? product;
    private bool isLoadingProduct = true;
    private List<ProductDto>? similarProducts;
    private List<ProductDto>? siblingProducts;


    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // A similar product opens in this same page, with only its Id changed.
        if (Id == loadedId) return;
        loadedId = Id;

        await Load();
    }

    private Task Load() => Task.WhenAll(LoadProduct(), LoadShelves());

    private async Task LoadProduct()
    {
        var id = Id;
        product = null;
        loadFailed = false;
        isLoadingProduct = true;

        try
        {
            var loaded = await productViewController.Get(id, CurrentCancellationToken);
            if (id == Id) product = loaded; // The shopper may have opened another product meanwhile.
        }
        catch (ResourceNotFoundException)
        {
            if (id == Id) NavigationManager.NotFound();
        }
        catch (Exception exp)
        {
            if (id == Id) loadFailed = true;
            ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);
        }
        finally
        {
            if (id == Id)
            {
                isLoadingProduct = false;
                StateHasChanged();
            }
        }
    }

    private async Task LoadShelves()
    {
        var id = Id;
        similarProducts = siblingProducts = null;

        ODataQuery query = new() { Top = 10, Select = ProductCard.Select, Expand = nameof(ProductDto.Images) };

        var shelves = await Task.WhenAll(
            LoadShelf(productViewController.WithQuery(query).GetSiblings(id, CurrentCancellationToken)),
            LoadShelf(productViewController.WithQuery(query).GetSimilar(id, CurrentCancellationToken)));

        if (id == Id) (siblingProducts, similarProducts) = (shelves[0], shelves[1]);
    }

    /// <summary>A shelf that can't be loaded is left out: the product above it is what the shopper came for.</summary>
    private async Task<List<ProductDto>> LoadShelf(Task<List<ProductDto>> loading)
    {
        try
        {
            return await loading;
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);
            return [];
        }
    }

    /// <summary>
    /// Up to the product's category, which leads to the home page showing only that category; the name is the page's title.
    /// </summary>
    private BitBreadcrumbItem[] BreadcrumbItems =>
    [
        new() { Text = Localizer[nameof(AppStrings.Home)], Href = CultureInfoManager.GetCurrentCultureUrl(PageUrls.Home) },
        .. string.IsNullOrWhiteSpace(product!.CategoryName) ? Array.Empty<BitBreadcrumbItem>() :
        [
            new()
            {
                Text = product.CategoryName,
                Class = "app-latin-digits",
                Href = product.CategoryId is null ? null : CultureInfoManager.GetCurrentCultureUrl($"{PageUrls.Home}?{HomePage.CategoryQueryKey}={product.CategoryId}")
            }
        ]
    ];

    private IEnumerable<(string Label, string Value)> Specifications =>
    [
        .. product!.Specifications.Select(specification => (specification.Name ?? string.Empty, specification.Value ?? string.Empty)),
        .. string.IsNullOrWhiteSpace(product.CategoryName) ? Array.Empty<(string, string)>() : [(Localizer[nameof(AppStrings.Category)], product.CategoryName)],
        (Localizer[nameof(AppStrings.ProductItemNumber)], product.ShortId.ToString(CultureInfo.InvariantCulture))
    ];

    /// <summary>A shopper hears that the last few are left, not how many the store holds.</summary>
    private (string IconName, BitColor Color, string Text) Stock => product!.StockQuantity switch
    {
        <= 0 => (BitIconName.StatusErrorFull, BitColor.Error, Localizer[nameof(AppStrings.ProductOutOfStock)]),
        1 => (BitIconName.Clock, BitColor.Warning, Localizer[nameof(AppStrings.ProductOnlyOneLeft)]),
        <= 5 => (BitIconName.Clock, BitColor.Warning, Localizer[nameof(AppStrings.ProductOnlyFewLeft), product.StockQuantity]),
        _ => (BitIconName.CompletedSolid, BitColor.Success, Localizer[nameof(AppStrings.ProductInStock)])
    };

    private IEnumerable<(string IconName, string Text)> Policies
    {
        get
        {
            if (product is { StockQuantity: > 0, DeliveryDays: { } deliveryDays })
                yield return (BitIconName.DeliveryTruck, deliveryDays switch
                {
                    0 => Localizer[nameof(AppStrings.ProductDeliveredSameDay)],
                    1 => Localizer[nameof(AppStrings.ProductDeliveredNextDay)],
                    _ => Localizer[nameof(AppStrings.ProductDeliveredInDays), deliveryDays]
                });

            if (product!.ReturnDays is > 0 and var returnDays)
                yield return (BitIconName.ReturnToSession, Localizer[nameof(AppStrings.ProductReturnsWithinDays), returnDays]);

            if (product.WarrantyMonths is > 0 and var months)
                yield return (BitIconName.Shield, months >= 24 && months % 12 is 0 ? Localizer[nameof(AppStrings.ProductWarrantyYears), months / 12] : Localizer[nameof(AppStrings.ProductWarrantyMonths), months]);
        }
    }

    /// <summary>
    /// More from the product's category, then similar products, each only once it has any.
    /// </summary>
    private IEnumerable<(string Id, string Title, List<ProductDto> Products)> Shelves
    {
        get
        {
            if (product is not null && siblingProducts is { Count: > 0 })
                yield return ("siblings-title", Localizer[nameof(AppStrings.MoreFromCategory), product.CategoryName ?? string.Empty], siblingProducts);

            if (similarProducts is { Count: > 0 })
                yield return ("similar-title", Localizer[nameof(AppStrings.SimilarProducts)], similarProducts);
        }
    }

    private static string FormatRating(double rating) => rating.ToString("0.0", CultureInfo.CurrentCulture);

    private string GetRatingAriaLabel(double rating, double max) => Localizer[nameof(AppStrings.ProductRatingAriaLabel), FormatRating(rating), max];

    /// <summary>
    /// An og:image may not be empty - several unfurlers draw a broken image rather than falling back - so a product
    /// with no picture shares the placeholder. It is a static asset of the web app, hence the page's own base url.
    /// </summary>
    private string ShareImageUrl => product?.GetPrimaryMediumImageUrl(AbsoluteServerAddress)
        ?? new Uri(new Uri(NavigationManager.BaseUri), ProductImage.PlaceholderSrc).ToString();

    /// <summary>
    /// The schema.org Product of this page, as JSON-LD.
    /// <para>
    /// <see cref="JsonObject"/> rather than a serialized anonymous type: the client heads are published trimmed (and
    /// AOT compiled on some), where an anonymous type has no metadata left and would emit <c>{}</c> at runtime only.
    /// The default encoder escapes angle brackets, so no value can close the script element.
    /// </para>
    /// </summary>
    private string BuildProductJsonLd()
    {
        var schema = new JsonObject
        {
            ["@context"] = "https://schema.org",
            ["@type"] = "Product",
            ["name"] = product!.Name,
            ["sku"] = product.ShortId.ToString(CultureInfo.InvariantCulture),
            ["image"] = ShareImageUrl,
            ["offers"] = new JsonObject
            {
                ["@type"] = "Offer",
                ["url"] = CanonicalUrl,
                ["price"] = product.Price,
                ["priceCurrency"] = product.CurrencyIso ?? "USD", // ProductDto's own documented fallback.
                ["availability"] = product.StockQuantity > 0 ? "https://schema.org/InStock" : "https://schema.org/OutOfStock"
            }
        };

        if (product.AverageRating is { } rating)
        {
            schema["aggregateRating"] = new JsonObject
            {
                ["@type"] = "AggregateRating",
                ["ratingValue"] = Math.Round(rating, 1),
                ["ratingCount"] = product.RatingsCount
            };
        }

        // Absent rather than null: a null is reported as an invalid property, a missing one is fine.
        if (string.IsNullOrWhiteSpace(product.DescriptionText) is false)
        {
            schema["description"] = product.DescriptionText;
        }

        if (string.IsNullOrWhiteSpace(product.CategoryName) is false)
        {
            schema["category"] = product.CategoryName;
        }

        return schema.ToJsonString();
    }
    //#if (signalR == true)

    private void AskAiAssistant()
    {
        PubSubService.Publish(ClientAppMessages.SEARCH_PRODUCTS, (string)Localizer[nameof(AppStrings.ProductAskAiQuestion), product!.Name!]);
    }
    //#endif
}
