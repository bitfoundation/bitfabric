using Bit.Fabric.Shared.Features.Audit.Dtos;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Audit.Data;

namespace Bit.Fabric.Workbench.Components.Pages.AppPages.Audit;

/// <summary>Hosts the app's activity log on the activity log's sample rows (See WorkbenchAuditController). The Row switch opens the newest row's details.</summary>
public partial class ActivityLogHost
{
    public const string PageKey = "activity-log";
    public const string RowSwitch = "row";
    public const string Open = "open";

    private bool isReady;

    private AuditEntryDto? OpenRow => Scenario.GetSwitch(RowSwitch) is Open ? AuditSampleRows.All[0] : null;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        await WhenStateRestored();

        isReady = true;
    }

    private async Task CloseRow(AuditEntryDto? entry)
    {
        if (entry is null)
        {
            await ReportScenario(Scenario.WithSwitch(RowSwitch, null));
        }
    }
}
