using Boilerplate.Workbench.Components.Pages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>
/// The admins' activity log (Audit_View): every row of the tenant the user is signed into, a global admin's included, searched
/// and filtered by person, item, action and period, a page at a time. A row opens its details in a panel.
/// </summary>
public partial class ActivityLogPage
{
    private AuditEntry[] entries = [];
    private AuditStatus status = AuditStatus.Loading;
    private AuditSampleService service = default!;

    [AutoInject] private ActivityLogStore store = default!;

    private AuditEntry? Selected => store.SelectedId is { } id ? entries.FirstOrDefault(e => e.Id == id) : null;

    private IEnumerable<AuditEntry> Filtered
    {
        get
        {
            IEnumerable<AuditEntry> rows = entries;
            var search = store.Search?.Trim();

            if (string.IsNullOrEmpty(search) is false)
            {
                rows = rows.Where(e => e.ItemTitle.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                                    || e.Actor.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
                                    || e.Actor.Email.Contains(search, StringComparison.CurrentCultureIgnoreCase));
            }

            if (store.Person is { } person)
                rows = rows.Where(e => e.Actor.Email == person);

            if (store.Kind is { } kind)
                rows = rows.Where(e => e.Kind.ToString() == kind);

            if (store.Action is { } action)
            {
                rows = rows.Where(e => action switch
                {
                    "added" => e.Action is AuditAction.Created,
                    "changed" => e.Action is not (AuditAction.Created or AuditAction.Deleted) && e.IsAccountEvent is false,
                    "deleted" => e.Action is AuditAction.Deleted,
                    _ => e.IsAccountEvent
                });
            }

            if (store.Period is "1")
                rows = rows.Where(e => DateOnly.FromDateTime(e.At.LocalDateTime) == DateOnly.FromDateTime(DateTime.Now));
            else if (store.Period is "7")
                rows = rows.Where(e => e.At > DateTimeOffset.Now.AddDays(-7));

            if (store.ItemId is { } itemId)
                rows = rows.Where(e => e.ItemId == itemId);

            return rows;
        }
    }

    private List<BitDropdownItem<string>> PersonItems =>
    [
        new() { Text = Localizer["Anyone"], Value = "" },
        .. entries.Select(e => e.Actor).Where(a => a.IsSystem is false && a.IsSomeone is false).DistinctBy(a => a.Email).OrderBy(a => a.Name)
                  .Select(a => new BitDropdownItem<string> { Text = a.Name, Value = a.Email })
    ];

    private List<BitDropdownItem<string>> KindItems =>
    [
        new() { Text = Localizer["Any item"], Value = "" },
        .. Enum.GetValues<AuditItemKind>().Select(k => new BitDropdownItem<string> { Text = AuditText.KindLabel(Localizer, k), Value = k.ToString() })
    ];

    private List<BitDropdownItem<string>> ActionItems =>
    [
        new() { Text = Localizer["Any action"], Value = "" },
        new() { Text = Localizer["Added"], Value = "added" },
        new() { Text = Localizer["Changed"], Value = "changed" },
        new() { Text = Localizer["Deleted"], Value = "deleted" },
        new() { Text = Localizer["Sign-ins and security"], Value = "account" }
    ];

    private List<BitDropdownItem<string>> PeriodItems =>
    [
        new() { Text = Localizer["Today"], Value = "1" },
        new() { Text = Localizer["Last 7 days"], Value = "7" },
        new() { Text = Localizer["Last 30 days"], Value = "30" },
        new() { Text = Localizer["Last year"], Value = "365" }
    ];

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    protected override async Task OnInitializedAsync()
    {
        Subscribe(store);
        service = new(ScenarioState);

        if (IsPrerendering)
            return;

        await WhenStateRestored();
        await Reload();
    }

    private async Task Reload()
    {
        status = AuditStatus.Loading;

        try
        {
            entries = await service.GetLog(CurrentCancellationToken);
            status = entries.Length == 0 ? AuditStatus.Empty : AuditStatus.Ready;
        }
        catch (WorkbenchSimulatedException)
        {
            status = AuditStatus.Failed;
        }
        catch (OperationCanceledException)
        {
        }
    }
}
