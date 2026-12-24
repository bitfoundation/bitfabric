using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Workbench.Components.Pages.Monitoring;

/// <summary>
/// Hosts the app's public status page, which has nothing of the app around it: the project the Project switch picks, in the
/// view's language, and following it by push in the case the Following switch picks, which a press of the page's own buttons
/// brings about. The Brand switch picks what the page's team set for its color and logo. Empty is an address with no status page.
/// </summary>
public partial class StatusPageHost
{
    public const string ProjectSwitch = "project";

    public const string FollowSwitch = "follow";

    public const string BrandSwitch = "brand";

    public const string DefaultProject = "yourapp";

    [AutoInject] private WorkbenchPushNotificationService pushNotificationService = default!;

    private SampleProject Project => (World.Find(Scenario.GetSwitch(ProjectSwitch) ?? DefaultProject) ?? World.Find(DefaultProject))!;

    private string Slug => Project.StatusPage.Slug!;

    private TenantProfileDto? Brand => SampleTeamBrands.Find(Scenario.GetSwitch(BrandSwitch));

    private bool HasStatusPage => Project.StatusPage.IsPublished && Scenario.Data is not WorkbenchDataState.Empty;

    protected override Task OnBeforeAppPage()
    {
        pushNotificationService.IsBlocked = Scenario.GetSwitch(FollowSwitch) is "denied";
        return Task.CompletedTask;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (IsReady is false || isFollowPressed)
            return;

        isFollowPressed = true;

        switch (Scenario.GetSwitch(FollowSwitch))
        {
            case "following" or "denied":
                await Press(".follow");
                break;
            case "unfollowed":
                await Press(".follow");
                await Press(".unfollow");
                break;
        }
    }

    private bool isFollowPressed;
}
