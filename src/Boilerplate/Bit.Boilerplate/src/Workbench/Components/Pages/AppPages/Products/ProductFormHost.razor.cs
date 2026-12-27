using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products;

public partial class ProductFormHost
{
    public const string ProductSwitch = "product";
    public const string NewProduct = "new";

    private Guid? ProductId => Scenario.GetSwitch(ProductSwitch) is NewProduct ? null : SampleCatalog.ProductId(1);
}
