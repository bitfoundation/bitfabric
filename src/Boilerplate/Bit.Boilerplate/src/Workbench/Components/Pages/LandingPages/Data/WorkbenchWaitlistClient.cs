using Microsoft.Extensions.Localization;
using Boilerplate.LandingPage.Client.Infrastructure.Services;

namespace Boilerplate.Workbench.Components.Pages.LandingPages.Data;

/// <summary>The landing page's waitlist without its server: every email gets the same answer, as on the site, and the data state makes joining wait or fail.</summary>
public partial class WorkbenchWaitlistClient : IWaitlistClient
{
    [AutoInject] private WorkbenchScenarioState scenarioState = default!;
    [AutoInject] private IStringLocalizer<LandingStrings> localizer = default!;

    public Task JoinAsync(WaitlistJoinRequest request, CancellationToken cancellationToken) => Load(cancellationToken);

    public Task ConfirmAsync(string token, CancellationToken cancellationToken) => Load(cancellationToken);

    public Task UnsubscribeAsync(string token, CancellationToken cancellationToken) => Load(cancellationToken);

    private async Task Load(CancellationToken cancellationToken)
    {
        try
        {
            await scenarioState.Load("landing-waitlist", () => true, () => true, cancellationToken);
        }
        catch (WorkbenchSimulatedException)
        {
            throw new WaitlistException(localizer[nameof(LandingStrings.WaitlistFailed)]);
        }
    }
}
