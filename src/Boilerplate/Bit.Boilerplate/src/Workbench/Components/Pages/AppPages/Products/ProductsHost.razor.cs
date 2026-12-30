using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products;

/// <summary>
/// Hosts the app's Products page on the sample store (See WorkbenchProductController), with a product's
/// history from its sample rows. The History switch opens the first product's history.
/// </summary>
public partial class ProductsHost
{
    public const string HistorySwitch = "history";

    private bool IsHistoryOpen => Scenario.GetSwitch(HistorySwitch) is ActivityLogHost.Open;

    private static ProductDto HistoryProduct => SampleCatalog.Products()[0];

    private async Task CloseHistory(bool isOpen)
    {
        if (isOpen is false)
        {
            await ReportScenario(Scenario.WithSwitch(HistorySwitch, null));
        }
    }
}
