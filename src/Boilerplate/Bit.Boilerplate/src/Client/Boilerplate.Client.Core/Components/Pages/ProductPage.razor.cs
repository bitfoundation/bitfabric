using System.Text.Json.Nodes;
using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages;

public partial class ProductPage
{
    /// <summary>
    /// <inheritdoc cref="ProductDto.ShortId"/>
    /// </summary>
    [Parameter] public int Id { get; set; }


    [AutoInject] private SignInModalService signInModalService = default!;
    [AutoInject] private IProductViewController productViewController = default!;


    private int loadedId;
    private ProductDto? product;
    private int quantity = 1;
    private List<ProductDto>? similarProducts;
    private List<ProductDto>? siblingProducts;
    private bool isLoadingProduct = true;
    private bool isLoadingSimilarProducts = true;
    private bool isLoadingSiblingProducts = true;


    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        // A similar product opens in this same page, with only its Id changed.
        if (Id == loadedId) return;
        loadedId = Id;

        product = null;
        similarProducts = siblingProducts = null;
        quantity = 1;
        isLoadingProduct = isLoadingSimilarProducts = isLoadingSiblingProducts = true;

        await Task.WhenAll(LoadProduct(), LoadSimilarProducts(), LoadSiblingProducts());
    }

    private async Task LoadProduct()
    {
        try
        {
            product = await productViewController.Get(Id, CurrentCancellationToken);
        }
        catch (ResourceNotFoundException)
        {
            NavigationManager.NotFound();
        }
        finally
        {
            isLoadingProduct = false;
            StateHasChanged();
        }
    }

    private async Task LoadSimilarProducts()
    {
        try
        {
            similarProducts = await productViewController
                .WithQuery(new ODataQuery { Top = 10 })
                .GetSimilar(Id, CurrentCancellationToken);
        }
        finally
        {
            isLoadingSimilarProducts = false;
            StateHasChanged();
        }
    }

    private async Task LoadSiblingProducts()
    {
        try
        {
            siblingProducts = await productViewController
                .WithQuery(new ODataQuery { Top = 10 })
                .GetSiblings(Id, CurrentCancellationToken);
        }
        finally
        {
            isLoadingSiblingProducts = false;
            StateHasChanged();
        }
    }

    private async Task Buy()
    {
        if ((await AuthenticationStateTask).User.IsAuthenticated() is false && await signInModalService.SignIn() is false)
        {
            SnackBarService.Error(Localizer[nameof(AppStrings.YouNeedToSignIn)]);
            return;
        }

        SnackBarService.Success(Localizer[nameof(AppStrings.PurchaseSuccessful)]);
    }

    private string? GetProductImageUrl(ProductDto? product) => product?.GetPrimaryMediumImageUrl(AbsoluteServerAddress);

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
                Href = product.CategoryId is null ? null : CultureInfoManager.GetCurrentCultureUrl($"{PageUrls.Home}?category={product.CategoryId}")
            }
        ]
    ];

    private IEnumerable<ProductSpecification> Specifications =>
    [
        .. string.IsNullOrWhiteSpace(product!.CategoryName) ? Array.Empty<ProductSpecification>() : [new(Localizer[nameof(AppStrings.Category)], product.CategoryName, AsTyped: true)],
        new(Localizer[nameof(AppStrings.ProductItemNumber)], product.ShortId.ToString(CultureInfo.InvariantCulture)),
        .. SampleSpecifications
    ];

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
    private string ShareImageUrl => GetProductImageUrl(product)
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
                ["availability"] = "https://schema.org/InStock"
            }
        };

        // No aggregateRating or review: the page's are samples, and a search engine reads them as the product's real reviews.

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
}
