using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Products;

/// <summary>
/// Hosts the app's Products page on the sample store (See WorkbenchProductController), with a product's
/// history from its sample rows. The History switch opens the first product's history. Show in activity log opens the Workbench's activity log on that product.
/// </summary>
public partial class ProductsHost
{
    public const string HistorySwitch = "history";

    [AutoInject] private WorkbenchAppLinks appLinks = default!;

    private IDisposable? linkHandler;

    private bool IsHistoryOpen => Scenario.GetSwitch(HistorySwitch) is ActivityLogHost.Open;

    private static ProductDto HistoryProduct => SampleCatalog.Products()[0];

    protected override void OnInitialized()
    {
        base.OnInitialized();

        linkHandler = appLinks.Add(FollowActivityLogLink);
    }

    /// <summary>Show in activity log opens the Workbench's activity log on the item its address names.</summary>
    private Func<Task>? FollowActivityLogLink(Uri target)
    {
        if (target.GetPath().TrimEnd('/').Equals(PageUrls.ActivityLog, StringComparison.OrdinalIgnoreCase) is false)
            return null;

        var itemId = AppQueryStringCollection.Parse(target.Query).GetValueOrDefault(AuditText.ItemIdQueryKey)?.ToString();

        return () =>
        {
            NavigationManager.NavigateTo(WorkbenchUrls.Preview(ActivityLogHost.PageKey, (Scenario with { Switches = null }).WithSwitch(ActivityLogHost.ItemSwitch, ActivityLogHost.SwitchValueOf(itemId)), PaneId));
            return Task.CompletedTask;
        };
    }

    private async Task CloseHistory(bool isOpen)
    {
        if (isOpen is false)
        {
            await ReportScenario(Scenario.WithSwitch(HistorySwitch, null));
        }
    }

    public override async ValueTask DisposeAsync()
    {
        linkHandler?.Dispose();

        await base.DisposeAsync();
    }
}
