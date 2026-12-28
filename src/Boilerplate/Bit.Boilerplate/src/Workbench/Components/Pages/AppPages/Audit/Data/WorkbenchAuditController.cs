//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;

/// <summary>
/// The stand-in for the app's <see cref="IAuditController"/>: the sample rows (See AuditSampleRows), filtered, ordered and
/// paged by the OData query the page sends, as the server's AuditController does. Your activity is the view's demo user's,
/// without another person's email, device and IP.
/// </summary>
public sealed class WorkbenchAuditController(WorkbenchScenarioState scenarioState)
    : WorkbenchQueryStandIn(scenarioState, "audit"), IAuditController
{
    public Task<PagedResponse<AuditEntryDto>> GetMine(CancellationToken cancellationToken)
    {
        var me = WorkbenchClaims.UserIdOf(ScenarioState.Scenario.User);

        return Load("mine", () => Paged(AuditSampleRows.All.Where(row => row.UserId == me || row.AboutUserId == me).Select(row =>
        {
            var copy = Copy(row);
            if (copy.UserId is { } by && by != me)
            {
                copy.UserEmail = copy.Device = copy.Ip = null;
            }
            return copy;
        })), NoRows<AuditEntryDto>, cancellationToken);
    }

    public Task<PagedResponse<AuditEntryDto>> GetLog(CancellationToken cancellationToken)
        => Load("log", () => Paged(Rows), NoRows<AuditEntryDto>, cancellationToken);

    private IEnumerable<AuditEntryDto> Rows => AuditSampleRows.All
        //#if (multitenant == true)
        // The whole app's rows, such as its settings', are a global admin's alone (AuditController.TenantRows).
        .Where(row => row.ItemType is not (AuditItemType.Setting or AuditItemType.Table or AuditItemType.BackgroundJob) || WorkbenchDemoUsers.Find(ScenarioState.Scenario.User).Role is AppRoles.GlobalAdmin)
        //#endif
        ;

    public Task<List<AuditPersonDto>> GetPeople(CancellationToken cancellationToken)
        => Load("people", () => AuditSampleRows.People.ToList(), () => [], cancellationToken);

    public Task<PagedResponse<AuditEntryDto>> GetItemHistory(AuditItemType itemType, string itemId, CancellationToken cancellationToken)
        => Load("history", () => Paged(Rows.Where(row => row.ItemType == itemType && row.ItemId == itemId)), NoRows<AuditEntryDto>, cancellationToken);
}
