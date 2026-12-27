//+:cnd:noEmit
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Settings;

/// <summary>
/// The signed-in user's own activity: their changes to the app's items, their sign-ins and their security changes, and what
/// others did to their account, by day, newest first, <see cref="PageSize"/> more at a time. No feature opens it, as everyone
/// may see what they did themselves (See specs/audit-log.md).
/// </summary>
public partial class ActivitySection
{
    private const int PageSize = 8;

    private const string AllFilter = "all";
    private const string ChangesFilter = "changes";
    private const string SecurityFilter = "security";


    [AutoInject] private IAuditController auditController = default!;


    private Guid? userId;
    private int totalCount;
    private bool isLoadingMore;
    private string filter = AllFilter;
    private List<AuditEntryDto> entries = [];
    private AuditListStatus status = AuditListStatus.Loading;

    private AuditText Text => field ??= new(Localizer, TimeZoneService, TimeProvider, Configuration);

    private (string Key, string Label)[] Filters =>
    [
        (AllFilter, Localizer[nameof(AppStrings.AuditFilterEverything)]),
        (ChangesFilter, Localizer[nameof(AppStrings.AuditChanges)]),
        (SecurityFilter, Localizer[nameof(AppStrings.AuditFilterSecurity)])
    ];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        userId = (await AuthenticationStateTask).User.GetUserId();

        await Reload();
    }

    private async Task Pick(string key)
    {
        if (filter == key) return;

        filter = key;

        await Reload();
    }

    private async Task Reload()
    {
        status = AuditListStatus.Loading;

        try
        {
            var page = await Read(skip: 0);

            entries = [.. page.Items];
            totalCount = (int)page.TotalCount;
            status = entries.Count == 0 ? AuditListStatus.Empty : AuditListStatus.Ready;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            status = AuditListStatus.Failed;
        }
    }

    private async Task ShowOlder()
    {
        isLoadingMore = true;

        try
        {
            var page = await Read(skip: entries.Count);

            entries.AddRange(page.Items.Where(item => entries.Any(e => e.Id == item.Id) is false));
            totalCount = (int)page.TotalCount;
        }
        finally
        {
            isLoadingMore = false;
        }
    }

    private Task<PagedResponse<AuditEntryDto>> Read(int skip)
    {
        var query = new ODataQuery
        {
            Top = PageSize,
            Skip = skip,
            OrderBy = $"{nameof(AuditEntryDto.At)} desc"
        };

        // Changes are what the user did to the app's items; sign-ins and security are their account's rows and what others did to it.
        if (filter is ChangesFilter)
        {
            query.AndFilter = $"{nameof(AuditEntryDto.UserId)} eq {userId} and {nameof(AuditEntryDto.Action)} ne '{AuditAction.DataRead}' and {nameof(AuditEntryDto.ItemType)} ne '{AuditItemType.Account}'";
        }
        else if (filter is SecurityFilter)
        {
            query.AndFilter = $"{nameof(AuditEntryDto.ItemType)} eq '{AuditItemType.Account}' or {nameof(AuditEntryDto.UserId)} ne {userId}";
        }

        return auditController.WithQuery(query.ToString()).GetMine(CurrentCancellationToken);
    }

    /// <summary>A row someone else wrote about the reader's account, such as an admin who ended their session; not a failed sign-in, whoever tried.</summary>
    private bool IsByOther(AuditEntryDto entry) => entry.UserId is { } by && by != userId;

    /// <summary>A row about a group the reader was added to or taken out of, which names the group rather than the reader.</summary>
    private static bool IsGroup(AuditEntryDto entry) => entry.ItemType is AuditItemType.UserGroup
        //#if (multitenant == true)
        or AuditItemType.Tenant
        //#endif
        ;

    /// <summary>
    /// What follows the time: the device and the IP of the reader's own rows, which another person's rows leave out, and how a
    /// sign-in went: its method, or why it failed.
    /// </summary>
    private IEnumerable<string> MetaParts(AuditEntryDto entry, bool byName, bool isSignIn)
    {
        if (byName) yield break;

        if (string.IsNullOrEmpty(entry.Device) is false) yield return entry.Device;

        if (string.IsNullOrEmpty(entry.Ip) is false) yield return entry.Ip;

        if (isSignIn && entry.Changes.Count > 0 && Text.Value(entry.Changes[0].Field, entry.Changes[0].After) is { } how) yield return how;
    }
}
