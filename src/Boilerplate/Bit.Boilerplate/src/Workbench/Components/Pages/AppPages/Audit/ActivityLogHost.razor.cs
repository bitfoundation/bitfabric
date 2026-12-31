//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;
//#endif

namespace Boilerplate.Workbench.Components.Pages.AppPages.Audit;

/// <summary>
/// Hosts the app's activity log on the activity log's sample rows (See WorkbenchAuditController). The Item switch opens it
/// on one item's rows, as an item's Show in activity log does, and a link of the app's to the activity log, such as that
/// one or the item filter's dismiss, sets it here. The Row switch opens the newest row's details.
/// </summary>
public partial class ActivityLogHost
{
    public const string PageKey = "activity-log";
    public const string ItemSwitch = "item";
    public const string RowSwitch = "row";
    public const string Open = "open";
    public const string OneProduct = "product";

    [AutoInject] private WorkbenchAppLinks appLinks = default!;

    private IDisposable? linkHandler;

    /// <summary>The item the Item switch opens the log on; null for every item.</summary>
    private (AuditItemType Type, string Id, string? Name)? Item
    {
        get
        {
            //#if (module == "Admin" || module == "Sales")
            if (Scenario.GetSwitch(ItemSwitch) is { } value && SampleCatalog.Products().Find(product => SwitchValueOf(product) == value) is { } product)
                return (AuditItemType.Product, product.Id.ToString(), product.Name);

            //#endif
            return null;
        }
    }

    /// <summary>The Item switch of a link to the activity log: the product it names, by its number in the sample store, or every item.</summary>
    public static WorkbenchScenario ReadAddress(WorkbenchScenario scenario, Uri address)
    {
        string? item = null;
        //#if (module == "Admin" || module == "Sales")
        var itemId = AppQueryStringCollection.Parse(address.Query).GetValueOrDefault(AuditText.ItemIdQueryKey)?.ToString();

        if (SampleCatalog.Products().Find(product => product.Id.ToString() == itemId) is { } product)
        {
            item = SwitchValueOf(product);
        }

        //#endif
        return scenario.WithSwitch(ItemSwitch, item);
    }
    //#if (module == "Admin" || module == "Sales")

    /// <summary>The first product is the switch's own option.</summary>
    private static string SwitchValueOf(ProductDto product) => product.ShortId is 1 ? OneProduct : $"{OneProduct}-{product.ShortId}";
    //#endif

    private AuditEntryDto? OpenRow => Scenario.GetSwitch(RowSwitch) is Open ? AuditSampleRows.All[0] : null;

    protected override void OnInitialized()
    {
        base.OnInitialized();

        linkHandler = appLinks.Add(FollowActivityLogLink);
    }

    /// <summary>The activity log's address, with or without an item, sets the Item switch, as the app's router would open the log on it.</summary>
    private Func<Task>? FollowActivityLogLink(Uri target)
    {
        if (target.GetPath().TrimEnd('/').Equals(PageUrls.ActivityLog, StringComparison.OrdinalIgnoreCase) is false)
            return null;

        return async () =>
        {
            await ReportScenario(ReadAddress(Scenario, target));
            StateHasChanged();
        };
    }

    private async Task CloseRow(AuditEntryDto? entry)
    {
        if (entry is null)
        {
            await ReportScenario(Scenario.WithSwitch(RowSwitch, null));
        }
    }

    public override async ValueTask DisposeAsync()
    {
        linkHandler?.Dispose();

        await base.DisposeAsync();
    }
}
