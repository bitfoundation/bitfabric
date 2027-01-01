using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Client.Core.Components.Pages.Products;

public partial class AddOrEditProductPage
{
    [AutoInject] IProductController productController = default!;
    [AutoInject] ICategoryController categoryController = default!;

    private bool isSaving;
    private bool loadFailed;
    private bool isUploading;
    private bool isLoading = true;
    private ProductDto product = new() { Id = Guid.CreateSequentialGuid() };
    private BitRichTextEditor bitRichTextEditor = default!;
    private string selectedCategoryId = string.Empty;
    private List<BitDropdownItem<string>> allCategoryList = [];
    private AppDataAnnotationsValidator validatorRef = default!;

    [Parameter] public Guid? Id { get; set; }

    private string CurrencySuffix => product.CurrencySymbol ?? product.CurrencyIso ?? "$";

    private string? PreviousPriceNote => product.PreviousPrice is null
        ? null
        : product.DiscountPercent is { } percent
            ? Localizer[nameof(AppStrings.ProductDiscountHint), percent]
            : Localizer[nameof(AppStrings.ProductPreviousPriceHint)];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            var categoryList = await categoryController.Get(CurrentCancellationToken);

            allCategoryList = [.. categoryList.Select(c => new BitDropdownItem<string>()
                                                           {
                                                               ItemType = BitDropdownItemType.Normal,
                                                               Text = c.Name ?? string.Empty,
                                                               Value = c.Id.ToString()
                                                           })];

            if (Id is null) return;

            product = await productController.Get(Id.Value, CurrentCancellationToken);
            selectedCategoryId = (product.CategoryId ?? default).ToString();
        }
        catch (Exception exp)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp);
        }
        finally
        {
            isLoading = false;
        }
    }

    private async Task Save()
    {
        if (isLoading || isSaving || isUploading) return;

        isSaving = true;

        try
        {
            product.DescriptionText = await bitRichTextEditor.GetTextAsync();
            product.Highlights = [.. product.Highlights.Where(highlight => string.IsNullOrWhiteSpace(highlight) is false)];
            product.Specifications = [.. product.Specifications.Where(row => string.IsNullOrWhiteSpace(row.Name) is false || string.IsNullOrWhiteSpace(row.Value) is false)];

            if (Id == default)
            {
                await productController.Create(product, CurrentCancellationToken);
            }
            else
            {
                await productController.Update(product, CurrentCancellationToken);
            }

            GoBack();
        }
        catch (ResourceValidationException exp)
        {
            validatorRef.DisplayErrors(exp);
        }
        finally
        {
            isSaving = false;
        }
    }

    private async Task InvalidateCache()
    {
        await productController.InvalidateCache(product.Id, CurrentCancellationToken);

        SnackBarService.Success(Localizer[nameof(AppStrings.ProductCacheInvalidated)]);
    }

    private void GoBack()
    {
        NavigationManager.NavigateTo(CultureInfoManager.GetCurrentCultureUrl(PageUrls.Products)); // The menu's address, whose page is kept (See AppRoutes)
    }

    private async Task Reload()
    {
        loadFailed = false;
        isLoading = true;
        product = new() { Id = Guid.CreateSequentialGuid() };
        selectedCategoryId = string.Empty;

        await LoadAsync();
    }
}
