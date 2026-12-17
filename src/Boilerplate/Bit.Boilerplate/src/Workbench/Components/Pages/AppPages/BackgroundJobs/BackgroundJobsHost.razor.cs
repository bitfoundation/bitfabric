using Boilerplate.Client.Core.Components.Pages.Management.BackgroundJobs;
using Boilerplate.Shared.Features.BackgroundJobs;
using Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs;

/// <summary>Hosts the app's Background jobs page on the sample jobs (See WorkbenchBackgroundJobsController). The Job details switch opens the newest failed job's details.</summary>
public partial class BackgroundJobsHost
{
    public const string PageKey = "background-jobs";
    public const string JobSwitch = "job";
    public const string Open = "open";

    [AutoInject] private TimeZoneService timeZoneService = default!;
    [AutoInject] private TimeProvider timeProvider = default!;
    [AutoInject] private IBackgroundJobsController backgroundJobsController = default!;

    private bool isReady;

    private BackgroundJobsText Text => field ??= new(AppLocalizer, timeZoneService, timeProvider);

    private string? OpenJobId => Scenario.GetSwitch(JobSwitch) is Open ? BackgroundJobsSamples.NewestFailedId : null;

    protected override async Task OnInitializedAsync()
    {
        await base.OnInitializedAsync();

        if (IsPrerendering)
            return;

        await WhenStateRestored();

        isReady = true;
    }

    private async Task Requeue(string id)
    {
        await backgroundJobsController.Retry([id], CurrentCancellationToken);
        await CloseJob(null);
    }

    private async Task Delete(string id)
    {
        await backgroundJobsController.Delete([id], CurrentCancellationToken);
        await CloseJob(null);
    }

    private async Task CloseJob(string? id)
    {
        if (id is null)
        {
            await ReportScenario(Scenario.WithSwitch(JobSwitch, null));
        }
    }
}
