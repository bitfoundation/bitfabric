using Boilerplate.Workbench.Components.Pages.Audit.Data;

namespace Boilerplate.Workbench.Components.Pages.Audit;

/// <summary>
/// The Products page with each product's history: the History button on a row (Audit_View, the access switch) opens a
/// panel of every change to it, newest first, who made it and from where, with a link to the activity log on that product.
/// </summary>
public partial class ProductHistoryPage
{
    public const string AccessSwitch = "access";
    public const string NoAuditAccess = "none";

    private AuditProduct[] products = [];
    private AuditEntry[] history = [];
    private AuditStatus status = AuditStatus.Loading;
    private AuditStatus historyStatus = AuditStatus.Loading;
    private string? loadedHistoryId;
    private bool isSmallScreen;
    private AuditSampleService service = default!;

    [AutoInject] private ProductHistoryStore store = default!;

    private bool CanSeeHistory => Scenario.GetSwitch(AccessSwitch) is not NoAuditAccess;

    private AuditProduct? HistoryProduct => CanSeeHistory && store.HistoryId is { } id ? products.FirstOrDefault(p => p.Id == id) : null;

    private IEnumerable<AuditProduct> Filtered => string.IsNullOrWhiteSpace(store.Search)
        ? products
        : products.Where(p => p.Name.Contains(store.Search.Trim(), StringComparison.CurrentCultureIgnoreCase)
                           || p.Category.Contains(store.Search.Trim(), StringComparison.CurrentCultureIgnoreCase));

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
            products = await service.GetProducts(CurrentCancellationToken);
            status = products.Length == 0 ? AuditStatus.Empty : AuditStatus.Ready;
        }
        catch (WorkbenchSimulatedException)
        {
            status = AuditStatus.Failed;
        }
        catch (OperationCanceledException)
        {
        }

        await LoadHistory();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The panel loads the product's history once it opens on a product it hasn't loaded yet.
        if (HistoryProduct is not null && loadedHistoryId != store.HistoryId)
        {
            await LoadHistory();
            StateHasChanged();
        }
    }

    private async Task LoadHistory()
    {
        if (HistoryProduct is not { } product)
            return;

        loadedHistoryId = product.Id;
        historyStatus = AuditStatus.Loading;

        try
        {
            history = await service.GetItemHistory(AuditItemKind.Product, product.Id, CurrentCancellationToken);
            historyStatus = history.Length == 0 ? AuditStatus.Empty : AuditStatus.Ready;
        }
        catch (WorkbenchSimulatedException)
        {
            historyStatus = AuditStatus.Failed;
        }
        catch (OperationCanceledException)
        {
        }
    }
}
