using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Client.Core.Components.Pages.Home;

public partial class ProductsCarousel
{
    [AutoInject] private IProductViewController productViewController = default!;


    private bool loadFailed;
    private bool isLoading = true;
    private List<ProductDto>? products;


    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await LoadAsync();
    }

    // A failed request and an empty catalogue are different things, and the spotlight must not show one as the other.
    private async Task LoadAsync()
    {
        loadFailed = false;
        isLoading = true;

        try
        {
            // Those with a picture first, then the newest, by the short number, which grows with each product added.
            products = await productViewController
                                .WithQuery(new ODataQuery
                                {
                                    Top = 6,
                                    OrderBy = $"{nameof(ProductDto.HasPrimaryImage)} desc,{nameof(ProductDto.ShortId)} desc"
                                })
                                .Get(CurrentCancellationToken);
        }
        catch (Exception exp)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None);
        }
        finally
        {
            isLoading = false;
        }
    }
}
