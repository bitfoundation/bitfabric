using Boilerplate.Shared.Features.BackgroundJobs;
using Boilerplate.Shared.Features.BackgroundJobs.Dtos;

namespace Boilerplate.Client.Core.Components.Pages.Management.BackgroundJobs;

/// <summary>The details of one job of the Background jobs page, read from the server while <see cref="JobId"/> is set.</summary>
public partial class BackgroundJobPanel
{
    [AutoInject] private IBackgroundJobsController backgroundJobsController = default!;

    [Parameter] public string? JobId { get; set; }

    [Parameter] public EventCallback<string?> JobIdChanged { get; set; }

    [Parameter, EditorRequired] public BackgroundJobsText Text { get; set; } = default!;

    [Parameter] public EventCallback<string> OnRequeue { get; set; }

    [Parameter] public EventCallback<string> OnDelete { get; set; }

    private BackgroundJobDetailsDto? job;
    private string? loadedId;
    private bool isLoading;

    /// <summary>Why the job last failed, while failing is where it stands.</summary>
    private BackgroundJobStateChangeDto? LastFailure => job is { State: BackgroundJobState.Failed }
        ? job.History.FirstOrDefault(change => BackgroundJobsText.Parse(change.State) is BackgroundJobState.Failed)
        : null;

    protected override async Task OnParamsSetAsync()
    {
        await base.OnParamsSetAsync();

        if (JobId == loadedId)
            return;

        loadedId = JobId;
        job = null;

        if (JobId is not { } id)
            return;

        isLoading = true;

        try
        {
            var details = await backgroundJobsController.GetJob(id, CurrentCancellationToken);

            if (id == JobId)
            {
                job = details;
            }
        }
        finally
        {
            if (id == JobId)
            {
                isLoading = false;
            }
        }
    }

    private static string? Data(BackgroundJobStateChangeDto change, string key) => change.Data.GetValueOrDefault(key);

    /// <summary>What a state change adds beyond its state, reason and time, with Hangfire's keys in words.</summary>
    private IEnumerable<(string Label, string Value, bool IsWords)> Facts(BackgroundJobStateChangeDto change)
    {
        foreach (var (key, value) in change.Data)
        {
            if (string.IsNullOrEmpty(value))
                continue;

            switch (key)
            {
                case "Queue":
                    yield return (Localizer[nameof(AppStrings.BackgroundJobsQueue)], value, false);
                    break;
                case "ServerId":
                    yield return (Localizer[nameof(AppStrings.BackgroundJobsServer)], value, false);
                    break;
                case "EnqueueAt" when DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var runsAt):
                    yield return (Localizer[nameof(AppStrings.BackgroundJobsRuns)], Text.Exact(runsAt), true);
                    break;
                case "Latency" when long.TryParse(value, CultureInfo.InvariantCulture, out var waited):
                    yield return (Localizer[nameof(AppStrings.BackgroundJobsWaited)], Text.Duration(TimeSpan.FromMilliseconds(waited)), true);
                    break;
                case "PerformanceDuration" when long.TryParse(value, CultureInfo.InvariantCulture, out var took):
                    yield return (Localizer[nameof(AppStrings.BackgroundJobsTook)], Text.Duration(TimeSpan.FromMilliseconds(took)), true);
                    break;
                case "Result":
                    yield return (Localizer[nameof(AppStrings.BackgroundJobsResult)], value, false);
                    break;
                case "ExceptionMessage" when change != LastFailure:
                    yield return (Localizer[nameof(AppStrings.Error)], value, false);
                    break;
            }
        }
    }
}
