using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages.Home;

public partial class FeaturedProducts
{
    /// <summary>A large tile and four small ones.</summary>
    private const int Count = 5;

    [AutoInject] private IProductViewController productViewController = default!;

    private bool loadFailed;
    private List<ProductDto>? products;

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await LoadAsync();
    }

    // A failed request and an empty catalogue are different things, and this must not show one as the other.
    private async Task LoadAsync()
    {
        products = null;
        loadFailed = false;

        try
        {
            // The newest products fill the places no featured one takes.
            products = await productViewController
                                .WithQuery(new ODataQuery
                                {
                                    Top = Count,
                                    Select = ProductCard.Select,
                                    Expand = nameof(ProductDto.Images),
                                    OrderBy = $"{nameof(ProductDto.IsFeatured)} desc,{nameof(ProductDto.CreatedOn)} desc"
                                })
                                .Get(CurrentCancellationToken);
        }
        catch (Exception exp)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);
        }
    }
}
