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

    /// <summary>The job the page has open (See BackgroundJobsPage).</summary>
    [SupplyParameterFromQuery(Name = "id")] private string? IdInUrl { get; set; }

    private string? openedIdInUrl;

    protected override async Task OnParametersSetAsync()
    {
        await base.OnParametersSetAsync();

        if (IdInUrl == openedIdInUrl)
            return;

        openedIdInUrl = IdInUrl;

        if (IdInUrl is null)
        {
            await ReportScenario(Scenario.WithSwitch(JobSwitch, null));
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender && Scenario.GetSwitch(JobSwitch) is Open)
        {
            NavigationManager.NavigateTo(NavigationManager.GetUriWithQueryParameter("id", BackgroundJobsSamples.NewestFailedId), replace: true);
        }
    }
}
