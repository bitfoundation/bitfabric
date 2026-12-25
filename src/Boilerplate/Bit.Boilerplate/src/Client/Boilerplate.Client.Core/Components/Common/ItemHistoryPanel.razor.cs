using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.Audit.Dtos;

namespace Boilerplate.Client.Core.Components.Common;

/// <summary>
/// One item's history (Audit_View): every row of the activity log about it, newest first, read each time the panel opens,
/// with Show in activity log, which opens the log filtered to it.
/// </summary>
public partial class ItemHistoryPanel
{
    [Parameter] public bool IsOpen { get; set; }

    [Parameter] public EventCallback<bool> IsOpenChanged { get; set; }

    [Parameter, EditorRequired] public AuditItemType ItemType { get; set; }

    [Parameter] public string? ItemId { get; set; }

    [Parameter] public string? ItemTitle { get; set; }


    [AutoInject] private IAuditController auditController = default!;


    private bool wasOpen;
    private int totalCount;
    private string? loadedItemId;
    private AuditEntryDto[] history = [];
    private AuditListStatus status = AuditListStatus.Loading;

    private AuditText Text => field ??= new(Localizer, TimeZoneService, TimeProvider, Configuration);

    private string ActivityLogUrl => AuditText.ActivityLogUrl(ItemType, ItemId, ItemTitle);

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        var opened = IsOpen && wasOpen is false;
        wasOpen = IsOpen;

        if (IsOpen && ItemId is not null && (opened || ItemId != loadedItemId))
        {
            await Load();
        }
    }

    private async Task Load()
    {
        if (ItemId is null) return;

        loadedItemId = ItemId;
        status = AuditListStatus.Loading;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
        {
            await IsOpenChanged.InvokeAsync(false);
            return;
        }

        try
        {
            var page = await auditController.WithQuery(new ODataQuery { OrderBy = $"{nameof(AuditEntryDto.At)} desc" })
                                            .GetItemHistory(ItemType, ItemId, CurrentCancellationToken);

            history = page.Items;
            totalCount = (int)page.TotalCount;
            status = history.Length == 0 ? AuditListStatus.Empty : AuditListStatus.Ready;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            status = AuditListStatus.Failed;
        }
    }
}
