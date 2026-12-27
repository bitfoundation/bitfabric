using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Audit.Dtos;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Management;

/// <summary>
/// Management > Activity log (Audit_View): the rows of the team the user is signed into, filtered by person, kind of item,
/// action, period and a search, paged and exported on the server (See bitfabric-internal/specs/audit-log.md). A row opens its
/// details in a panel.
/// </summary>
public partial class ActivityLogPage
{
    private const string DefaultPeriod = "30";


    [CascadingParameter] public TenantDto? CurrentTenant { get; set; }

    [AutoInject] private IAuditController auditController = default!;


    private string? search;
    private string? person;
    private string? kind;
    private string? action;
    private string period = DefaultPeriod;
    private int totalCount;
    private AuditEntryDto? selected;
    private List<AuditPersonDto> people = [];
    private BitDataGrid<AuditEntryDto>? dataGrid;
    private AuditListStatus status = AuditListStatus.Loading;
    private bool isGlobalAdmin;

    private AuditText Text => field ??= new(Localizer, TimeZoneService, TimeProvider, Configuration);

    /// <summary>Whether the user narrowed the rows down beyond the period, so an empty answer is no match rather than an empty log.</summary>
    private bool IsNarrowed => string.IsNullOrWhiteSpace(search) is false || person is not null || kind is not null || action is not null;

    private string SubtitleText
    {
        get
        {
            if (CurrentTenant?.DisplayName is { } tenant)
                return isGlobalAdmin
                    ? Localizer[nameof(AppStrings.AuditLogOfTenantAndWholeAppSubtitle), tenant]
                    : Localizer[nameof(AppStrings.AuditLogOfTenantSubtitle), tenant];

            return Localizer[nameof(AppStrings.AuditLogSubtitle)];
        }
    }

    private List<BitDropdownItem<string>> PersonItems =>
    [
        new() { Text = Localizer[nameof(AppStrings.AuditAnyone)], Value = "" },
        .. people.Select(p => new BitDropdownItem<string> { Text = p.Name ?? Localizer[nameof(AppStrings.AuditDeletedUser)], Value = p.Id.ToString() })
    ];

    private List<BitDropdownItem<string>> KindItems =>
    [
        new() { Text = Localizer[nameof(AppStrings.AuditAnyItem)], Value = "" },
        .. Enum.GetValues<AuditItemType>().Select(type => new BitDropdownItem<string> { Text = Text.KindLabel(type), Value = type.ToString() })
    ];

    private List<BitDropdownItem<string>> ActionItems =>
    [
        new() { Text = Localizer[nameof(AppStrings.AuditAnyAction)], Value = "" },
        new() { Text = Localizer[nameof(AppStrings.AuditActionCreated)], Value = "added" },
        new() { Text = Localizer[nameof(AppStrings.AuditActionUpdated)], Value = "changed" },
        new() { Text = Localizer[nameof(AppStrings.AuditActionDeleted)], Value = "deleted" },
        new() { Text = Localizer[nameof(AppStrings.AuditFilterSecurity)], Value = "account" }
    ];

    private List<BitDropdownItem<string>> PeriodItems =>
    [
        new() { Text = Localizer[nameof(AppStrings.AuditToday)], Value = "1" },
        new() { Text = Localizer[nameof(AppStrings.AuditLast7Days)], Value = "7" },
        new() { Text = Localizer[nameof(AppStrings.AuditLast30Days)], Value = DefaultPeriod },
        new() { Text = Localizer[nameof(AppStrings.AuditLastYear)], Value = "365" }
    ];

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        isGlobalAdmin = (await AuthenticationStateTask).User.IsInRole(AppRoles.GlobalAdmin);

        try
        {
            people = await auditController.GetPeople(CurrentCancellationToken);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            // The rows below say what went wrong; the filter by person just offers no one.
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private async Task<BitDataGridReadResult<AuditEntryDto>> LoadRows(BitDataGridReadRequest request)
    {
        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                if (request.Take is not null)
                {
                    status = AuditListStatus.Failed;
                }

                return new([], 0);
            }

            var query = new ODataQuery
            {
                Top = request.Take, // null when exporting (CSV/Excel) so the server returns every matching row.
                Skip = request.Skip,
                OrderBy = $"{nameof(AuditEntryDto.At)} desc"
            };

            var since = period switch
            {
                "1" => Text.StartOfDay(0),
                "7" => TimeProvider.GetUtcNow().AddDays(-7),
                "365" => TimeProvider.GetUtcNow().AddDays(-365),
                _ => TimeProvider.GetUtcNow().AddDays(-30)
            };

            query.AndFilter = $"{nameof(AuditEntryDto.At)} ge {since.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)}";

            if (person is not null)
            {
                query.AndFilter = $"{nameof(AuditEntryDto.UserId)} eq {person}";
            }

            if (kind is not null)
            {
                query.AndFilter = $"{nameof(AuditEntryDto.ItemType)} eq '{kind}'";
            }

            query.AndFilter = action switch
            {
                "added" => $"{nameof(AuditEntryDto.Action)} eq '{AuditAction.Created}'",
                "deleted" => $"{nameof(AuditEntryDto.Action)} eq '{AuditAction.Deleted}'",
                "changed" => $"{nameof(AuditEntryDto.Action)} ne '{AuditAction.Created}' and {nameof(AuditEntryDto.Action)} ne '{AuditAction.Deleted}' and {nameof(AuditEntryDto.Action)} ne '{AuditAction.DataRead}' and {nameof(AuditEntryDto.ItemType)} ne '{AuditItemType.Account}'",
                "account" => $"{nameof(AuditEntryDto.ItemType)} eq '{AuditItemType.Account}'",
                _ => string.Empty
            };

            if (string.IsNullOrWhiteSpace(request.Search) is false)
            {
                var text = Escape(request.Search.Trim().ToLowerInvariant());
                query.AndFilter = string.Join(" or ", new[] { nameof(AuditEntryDto.ItemTitle), nameof(AuditEntryDto.UserName), nameof(AuditEntryDto.UserEmail) }
                                                          .Select(field => $"contains(tolower({field}),'{text}')"));
            }

            var page = await auditController.WithQuery(query.ToString()).GetLog(request.CancellationToken);

            // An export reads every row once (Take is null), which says nothing about what the grid shows.
            if (request.Take is not null)
            {
                totalCount = (int)page.TotalCount;
                status = page.TotalCount == 0 && IsNarrowed is false ? AuditListStatus.Empty : AuditListStatus.Ready;
            }

            return new BitDataGridReadResult<AuditEntryDto>(page.Items, (int)page.TotalCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            ExceptionHandler.Handle(exp, request.Take is null ? ExceptionDisplayKind.Default : ExceptionDisplayKind.None);

            if (request.Take is not null)
            {
                status = AuditListStatus.Failed;
            }

            return new BitDataGridReadResult<AuditEntryDto>([], 0);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private async Task Search(string? text)
    {
        search = text;

        if (dataGrid is null) return;

        await dataGrid.SearchAsync(string.IsNullOrWhiteSpace(text) ? null : text);
    }

    /// <summary>Reads the rows again from the first page, after a filter changed or a read failed.</summary>
    private async Task Refresh()
    {
        if (dataGrid is null) return;

        status = AuditListStatus.Loading;

        if (dataGrid.CurrentPage > 1)
        {
            await dataGrid.GoToPageAsync(1);
        }
        else
        {
            await dataGrid.RefreshAsync();
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrEmpty(value) ? null : value;

    private static string Escape(string value) => value.Replace("'", "''");
}
