using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;

/// <summary>
/// The stand-in for the app's <see cref="IAuditController"/>: the sample rows (See AuditSampleRows), filtered, ordered and
/// paged by the OData query the page sends, as the server's AuditController does. Your activity is the view's demo user's,
/// without another person's email, device and IP.
/// </summary>
public sealed class WorkbenchAuditController(WorkbenchScenarioState scenarioState)
    : WorkbenchStandIn(scenarioState, "audit"), IAuditController, ICloneable
{
    private AppQueryStringCollection query = new();

    public Task<PagedResponse<AuditEntryDto>> GetMine(CancellationToken cancellationToken)
    {
        var me = WorkbenchClaims.UserIdOf(ScenarioState.Scenario.User);

        return Load("mine", () => WorkbenchODataQuery.Apply(AuditSampleRows.All.Where(row => row.UserId == me || row.AboutUserId == me).Select(row =>
        {
            var copy = Copy(row);
            if (copy.UserId is { } by && by != me)
            {
                copy.UserEmail = copy.Device = copy.Ip = null;
            }
            return copy;
        }), query), Empty, cancellationToken);
    }

    public Task<PagedResponse<AuditEntryDto>> GetLog(CancellationToken cancellationToken)
        => Load("log", () => WorkbenchODataQuery.Apply(AuditSampleRows.All, query), Empty, cancellationToken);

    public Task<List<AuditPersonDto>> GetPeople(CancellationToken cancellationToken)
        => Load("people", () => AuditSampleRows.People.ToList(), () => [], cancellationToken);

    public Task<PagedResponse<AuditEntryDto>> GetItemHistory(AuditItemType itemType, string itemId, CancellationToken cancellationToken)
        => Load("history", () => WorkbenchODataQuery.Apply(AuditSampleRows.All.Where(row => row.ItemType == itemType && row.ItemId == itemId), query), Empty, cancellationToken);

    public void AddQueryString(string key, object? value) => query[key] = value;

    public void AddQueryStrings(Dictionary<string, object?> queryString)
    {
        foreach (var (key, value) in queryString)
        {
            query[key] = value;
        }
    }

    public object Clone()
    {
        var clone = (WorkbenchAuditController)MemberwiseClone();
        clone.query = new();
        clone.AddQueryStrings(query);
        return clone;
    }

    private static PagedResponse<AuditEntryDto> Empty() => new([], 0);
}
