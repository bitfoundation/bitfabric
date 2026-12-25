//+:cnd:noEmit
using System.Text.RegularExpressions;
using Boilerplate.Shared.Features.Audit.Dtos;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;
//#if (module == "Admin" || module == "Sales")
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

    /// <summary>The items the Item switch opens the log on, by the switch's value.</summary>
    public static readonly Dictionary<string, string> Items = new()
    {
        //#if (module == "Admin" || module == "Sales")
        [OneProduct] = SampleCatalog.ProductId(1).ToString(),
        //#endif
    };

    [AutoInject] private WorkbenchAppLinks appLinks = default!;

    private bool isReady;
    private IDisposable? linkHandler;

    /// <summary>The newest row about the item the Item switch opens the log on, which gives its kind and title.</summary>
    private AuditEntryDto? Item => Items.GetValueOrDefault(Scenario.GetSwitch(ItemSwitch) ?? string.Empty) is { } id ? AuditSampleRows.All.FirstOrDefault(row => row.ItemId == id) : null;

    /// <summary>The Item switch's value for an item's id: null for every item, or for one the switch doesn't offer.</summary>
    public static string? SwitchValueOf(string? itemId) => Items.FirstOrDefault(item => item.Value == itemId).Key;

    private AuditEntryDto? OpenRow => Scenario.GetSwitch(RowSwitch) is Open ? AuditSampleRows.All[0] : null;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        await WhenStateRestored();

        linkHandler = appLinks.Add(FollowActivityLogLink);

        isReady = true;
    }

    /// <summary>The activity log's address, with or without an item, sets the Item switch, as the app's router would open the log on it.</summary>
    private Func<Task>? FollowActivityLogLink(Uri target)
    {
        if (CultureSegmentRegex().Replace(target.AbsolutePath, string.Empty).TrimEnd('/').Equals(PageUrls.ActivityLog, StringComparison.OrdinalIgnoreCase) is false)
            return null;

        var itemId = AppQueryStringCollection.Parse(target.Query).GetValueOrDefault(AuditText.ItemIdQueryKey)?.ToString();

        return async () =>
        {
            await ReportScenario(Scenario.WithSwitch(ItemSwitch, SwitchValueOf(itemId)));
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

    /// <summary>The culture segment the app's routes may start with, such as /fa-IR/activity-log.</summary>
    [GeneratedRegex("^/[a-z]{2}-[A-Z]{2}(?=/|$)")]
    private static partial Regex CultureSegmentRegex();
}
