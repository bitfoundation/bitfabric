using Bit.Fabric.Shared.Features.BackgroundJobs;
using Bit.Fabric.Shared.Features.BackgroundJobs.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Management.BackgroundJobs;

/// <summary>
/// Management > Background jobs (Jobs_Manage), the app's own page for Hangfire's jobs (bit Boilerplate's
/// specs/background-jobs.md). A tile picks the list below it: a state's jobs, paged by the server, or the recurring jobs. A row
/// opens the job's details (<see cref="BackgroundJobPanel"/>). While Auto refresh is on, the counts, the chart and the list
/// are read again every few seconds.
/// </summary>
public partial class BackgroundJobsPage
{
    private static readonly TimeSpan RefreshEvery = TimeSpan.FromSeconds(5);

    [AutoInject] private IBackgroundJobsController backgroundJobsController = default!;

    /// <summary>The open job, so a link and a reload open it.</summary>
    [SupplyParameterFromQuery(Name = "id")] private string? IdInUrl { get; set; }

    private BackgroundJobsOverviewDto? overview;
    private BackgroundJobsHistoryDto? history;
    private bool recurringFailed;
    private List<RecurringJobDto>? recurring;
    private bool overviewFailed;
    private DateTimeOffset? updatedAt;

    private BackgroundJobState selected = BackgroundJobState.Succeeded;
    private bool showRecurring;
    private BackgroundJobsPeriod period = BackgroundJobsPeriod.Day;
    private bool autoRefresh = true;

    private bool jobsFailed;
    private BitDataGrid<BackgroundJobDto>? jobsGrid;
    private IReadOnlyList<BackgroundJobDto> selectedJobs = [];
    private string? openJobId;
    private string? openedIdInUrl;

    private string[] pendingDelete = [];
    private bool isDeleteDialogOpen;

    private BitChartData historyData = new();
    private BitChartOptions historyOptions = new();

    private PeriodicTimer? timer;

    private BackgroundJobsText Text => field ??= new(Localizer, TimeZoneService, TimeProvider);

    private string WhenTitle => selected switch
    {
        BackgroundJobState.Scheduled => Localizer[nameof(AppStrings.BackgroundJobsRuns)],
        BackgroundJobState.Processing => Localizer[nameof(AppStrings.BackgroundJobsStarted)],
        BackgroundJobState.Enqueued => Localizer[nameof(AppStrings.BackgroundJobsQueued)],
        _ => Localizer[nameof(AppStrings.AuditWhen)]
    };

    private string? HistoryDescription => history is null ? null
        : Localizer[nameof(AppStrings.BackgroundJobsHistorySummary), history.Succeeded.Sum().ToString("N0", CultureInfo.CurrentCulture), history.Failed.Sum().ToString("N0", CultureInfo.CurrentCulture)].Value;

    /// <summary>In a right-to-left language the chart's legend and tooltip read from the right, while time runs left to right.</summary>
    private static BitDir? ChartDir => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft ? BitDir.Rtl : null;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (InPrerenderSession || IdInUrl == openedIdInUrl) return;

        openJobId = openedIdInUrl = IdInUrl;
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        // A failed job is what someone opening this page usually came for.
        await LoadOverview();

        if (overview is { Failed: > 0 })
        {
            await SelectState(BackgroundJobState.Failed);
        }

        StateHasChanged();

        await LoadHistory();

        StateHasChanged();

        _ = KeepCurrent();
    }

    private async Task KeepCurrent()
    {
        timer = new PeriodicTimer(RefreshEvery, TimeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(CurrentCancellationToken))
            {
                if (autoRefresh is false || isDeleteDialogOpen)
                    continue;

                await InvokeAsync(async () =>
                {
                    // Nobody may be here to confirm it's them, so nothing is asked until the user reads or changes something.
                    if (await AuthorizationService.IsAuthorized((await AuthenticationStateTask).User, AuthPolicies.ELEVATED_ACCESS) is false)
                        return;

                    await Refresh(showErrors: false);
                    StateHasChanged();
                });
            }
        }
        catch (OperationCanceledException) { }
    }

    private async Task RefreshAll()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await Refresh(showErrors: true);
    }

    private async Task Refresh(bool showErrors)
    {
        await LoadOverview(showErrors);
        await LoadHistory();

        if (showRecurring)
        {
            await LoadRecurring();
        }
        else if (jobsGrid is not null)
        {
            await jobsGrid.RefreshAsync();
        }
    }

    private async Task LoadOverview(bool showErrors = true)
    {
        try
        {
            overview = await backgroundJobsController.GetOverview(CurrentCancellationToken);
            overviewFailed = false;
            updatedAt = TimeProvider.GetUtcNow();
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            overviewFailed = true;
            ExceptionHandler.Handle(exp, showErrors && overview is not null ? ExceptionDisplayKind.Default : ExceptionDisplayKind.None);
        }
    }

    private async Task LoadHistory()
    {
        try
        {
            history = await backgroundJobsController.GetHistory(period, CurrentCancellationToken);
            BuildChart(history);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private async Task LoadRecurring()
    {
        try
        {
            recurring = await backgroundJobsController.GetRecurringJobs(CurrentCancellationToken);
            recurringFailed = false;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            recurringFailed = recurring is null;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
    }

    private async Task<BitDataGridReadResult<BackgroundJobDto>> LoadJobs(BitDataGridReadRequest request)
    {
        try
        {
            if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false)
            {
                jobsFailed = true;
                return new([], 0);
            }

            var byTime = request.Sorts.FirstOrDefault(sort => sort.ColumnId == nameof(BackgroundJobDto.At));
            bool? ascending = byTime is null ? null : byTime.Direction is BitDataGridSortDirection.Ascending;

            var page = await backgroundJobsController.GetJobs(selected, request.Skip, request.Take ?? 100, ascending, request.CancellationToken);

            // Rows that left the list since they were selected can no longer be acted on here.
            selectedJobs = [.. selectedJobs.Where(job => page.Items.Any(item => item.Id == job.Id))];

            jobsFailed = false;

            return new BitDataGridReadResult<BackgroundJobDto>(page.Items, (int)page.TotalCount);
        }
        catch (Exception) when (request.CancellationToken.IsCancellationRequested) // A newer read took its place
        {
            return new([], 0);
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            jobsFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);

            return new BitDataGridReadResult<BackgroundJobDto>([], 0);
        }
        finally
        {
            StateHasChanged();
        }
    }

    private async Task SelectState(BackgroundJobState state)
    {
        if (state == selected && showRecurring is false)
            return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        selected = state;
        showRecurring = false;
        selectedJobs = [];

        // A new grid reads its first page by itself; the one already shown is told to.
        StateHasChanged();

        if (jobsGrid is not null)
        {
            if (jobsGrid.CurrentPage > 1)
            {
                await jobsGrid.GoToPageAsync(1);
            }
            else
            {
                await jobsGrid.RefreshAsync();
            }
        }
    }

    private async Task SelectRecurring()
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        showRecurring = true;
        selectedJobs = [];

        await LoadRecurring();
    }

    private async Task PickPeriod(string? key)
    {
        if (Enum.TryParse<BackgroundJobsPeriod>(key, out var picked) is false || picked == period)
            return;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        period = picked;
        history = null;

        await LoadHistory();
    }

    private void SetAutoRefresh(bool value) => autoRefresh = value;

    private async Task OpenJob(string id)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        ShowJob(id);
    }

    private void CloseJob(string? id)
    {
        if (id is null)
        {
            ShowJob(null);
        }
    }

    private void ShowJob(string? id)
    {
        openJobId = id;

        // Replaced, as the open panel is already a step for Back (See AppBitParams).
        NavigationManager.NavigateTo(NavigationManager.GetUriWithQueryParameter("id", id), replace: true);
    }

    private async Task Requeue(string[] ids)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await backgroundJobsController.Retry(ids, CurrentCancellationToken);

        SnackBarService.Success(ids.Length == 1 ? Localizer[nameof(AppStrings.BackgroundJobsRequeuedOne), ids[0]] : Localizer[nameof(AppStrings.BackgroundJobsRequeuedMany), ids.Length]);

        await AfterChange(ids);
    }

    private void AskToDelete(string[] ids)
    {
        pendingDelete = ids;
        isDeleteDialogOpen = true;
    }

    private async Task DeletePending()
    {
        var ids = pendingDelete;

        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await backgroundJobsController.Delete(ids, CurrentCancellationToken);

        SnackBarService.Success(ids.Length == 1 ? Localizer[nameof(AppStrings.BackgroundJobsDeletedOne), ids[0]] : Localizer[nameof(AppStrings.BackgroundJobsDeletedMany), ids.Length]);

        await AfterChange(ids);
    }

    private async Task AfterChange(string[] ids)
    {
        selectedJobs = [.. selectedJobs.Where(job => ids.Contains(job.Id) is false)];

        if (openJobId is not null && ids.Contains(openJobId))
        {
            ShowJob(null);
        }

        await Refresh(showErrors: true);
    }

    private async Task RunRecurring(RecurringJobDto job)
    {
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken) is false) return;

        await backgroundJobsController.RunRecurringJob(job.Id, CurrentCancellationToken);

        SnackBarService.Success(Localizer[nameof(AppStrings.BackgroundJobsRecurringStarted), job.Id]);

        await Refresh(showErrors: true);
    }

    /// <summary>
    /// Succeeded runs as an area on the left axis and failures as bars on their own axis at the right, so a handful of
    /// failures among thousands of runs still stands out.
    /// </summary>
    private void BuildChart(BackgroundJobsHistoryDto data)
    {
        var labels = data.Starts.Select(start => Text.Local(start).ToString(period is BackgroundJobsPeriod.Day ? "HH:mm" : "ddd d", CultureInfo.CurrentCulture)).ToList();
        var succeededColor = BackgroundJobsText.StateColorVar(BackgroundJobState.Succeeded);
        var failedColor = BackgroundJobsText.StateColorVar(BackgroundJobState.Failed);

        historyData = new()
        {
            Labels = labels,
            Datasets =
            {
                new()
                {
                    Label = Localizer[nameof(AppStrings.BackgroundJobsStateFailed)],
                    Type = BitChartType.Bar,
                    YAxisID = "failed",
                    Data = [.. data.Failed.Select(value => (double?)value)],
                    BackgroundColor = $"var({failedColor})",
                    BorderRadius = 3,
                    MaxBarThickness = 14,
                    Order = 0
                },
                new()
                {
                    Label = Localizer[nameof(AppStrings.BackgroundJobsStateSucceeded)],
                    YAxisID = "y",
                    Data = [.. data.Succeeded.Select(value => (double?)value)],
                    BorderColor = $"var({succeededColor})",
                    BackgroundColor = $"color-mix(in srgb, var({succeededColor}) 14%, transparent)",
                    Fill = BitChartFillMode.Origin,
                    BorderWidth = 2,
                    PointRadius = 0,
                    Tension = 0.35,
                    Order = 1
                }
            }
        };

        historyOptions = new()
        {
            MaintainAspectRatio = false,
            Culture = CultureInfo.CurrentUICulture,
            Interaction = new BitChartInteractionOptions { Mode = BitChartInteractionMode.Index, Intersect = false },
            Plugins = new BitChartPluginOptions { Legend = new BitChartLegendOptions { Placement = BitPlacement.Bottom } },
            Scales =
            {
                ["x"] = new BitChartScaleOptions { Id = "x", Type = BitChartScaleType.Category, Grid = new BitChartGridOptions { Display = false }, Ticks = new BitChartTickOptions { AutoSkip = true, MaxTicksLimit = 7 } },
                ["y"] = new BitChartScaleOptions { Id = "y", Type = BitChartScaleType.Linear, BeginAtZero = true, SuggestedMax = 4, Ticks = new BitChartTickOptions { MaxTicksLimit = 5, Precision = 0 } },
                ["failed"] = new BitChartScaleOptions
                {
                    Id = "failed",
                    Type = BitChartScaleType.Linear,
                    Placement = BitPlacement.Right,
                    BeginAtZero = true,
                    SuggestedMax = 4,
                    Grid = new BitChartGridOptions { Display = false },
                    Ticks = new BitChartTickOptions { MaxTicksLimit = 5, Precision = 0, Color = $"var({failedColor})" }
                }
            }
        };
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        timer?.Dispose();

        await base.DisposeAsync(disposing);
    }
}
