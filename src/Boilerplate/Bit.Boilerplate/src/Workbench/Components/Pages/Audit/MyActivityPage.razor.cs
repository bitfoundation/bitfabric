using Boilerplate.Workbench.Components.Pages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>
/// The signed-in user's own activity: their changes to the app's items, their sign-ins and their security changes, and what
/// others did to their account, by day, newest first, a page at a time. No feature opens it, as everyone may see what they
/// did themselves.
/// </summary>
public partial class MyActivityPage
{
    private const int PageSize = 8;

    private AuditEntry[] entries = [];
    private AuditStatus status = AuditStatus.Loading;
    private AuditSampleService service = default!;

    [AutoInject] private MyActivityStore store = default!;

    private string CurrentFilter => store.Filter ?? "all";

    private (string Key, string Label)[] Filters =>
    [
        ("all", Localizer["Everything"]),
        ("changes", Localizer["Changes"]),
        ("security", Localizer["Sign-ins and security"])
    ];

    private IEnumerable<AuditEntry> Filtered => CurrentFilter switch
    {
        "changes" => entries.Where(e => IsByOther(e) is false && e.IsAccountEvent is false),
        "security" => entries.Where(e => e.IsAccountEvent || IsByOther(e)),
        _ => entries
    };

    /// <summary>A row someone else wrote about the reader's account: an admin who ended their session, or a failed sign-in.</summary>
    private static bool IsByOther(AuditEntry entry) => entry.Actor != AuditSamples.Yas;

    private IEnumerable<AuditEntry> Shown => Filtered.Take(PageSize + store.More);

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
            entries = await service.GetMine(CurrentCancellationToken);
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
