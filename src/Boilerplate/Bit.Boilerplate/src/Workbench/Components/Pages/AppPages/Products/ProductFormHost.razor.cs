using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products;

public partial class ProductFormHost
{
    public const string ProductSwitch = "product";
    public const string NewProduct = "new";

    private Guid? ProductId => Scenario.GetSwitch(ProductSwitch) switch
    {
        NewProduct => null,
        { } value when int.TryParse(value, CultureInfo.InvariantCulture, out var number) => SampleCatalog.ProductId(number),
        _ => SampleCatalog.ProductId(1)
    };

    /// <summary>The product a link to the form names, by its number in the sample store, or a new one when it names none.</summary>
    public static WorkbenchScenario ReadAddress(WorkbenchScenario scenario, Uri address)
    {
        var product = Guid.TryParse(address.Segments[^1], out var id) ? SampleCatalog.Products().Find(product => product.Id == id) : null;

        return scenario.WithSwitch(ProductSwitch, product?.ShortId.ToString(CultureInfo.InvariantCulture) ?? NewProduct);
    }
}
