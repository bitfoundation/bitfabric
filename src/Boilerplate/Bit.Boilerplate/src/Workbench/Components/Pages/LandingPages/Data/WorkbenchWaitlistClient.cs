using Microsoft.Extensions.Localization;
using Boilerplate.LandingPage.Client.Resources;
using Boilerplate.LandingPage.Client.Infrastructure.Models;
using Boilerplate.LandingPage.Client.Infrastructure.Services;

namespace Boilerplate.Workbench.Components.Pages.LandingPages.Data;

/// <summary>The landing page's waitlist without its server: every email gets the same place, and the data state makes joining wait or fail.</summary>
public partial class WorkbenchWaitlistClient : IWaitlistClient
{
    private const int SamplePosition = 1204;

    [AutoInject] private WorkbenchScenarioState scenarioState = default!;
    [AutoInject] private IStringLocalizer<LandingStrings> localizer = default!;

    public Task<WaitlistJoinResult> JoinAsync(WaitlistJoinRequest request, CancellationToken cancellationToken) =>
        Load(new WaitlistJoinResult(SamplePosition, AlreadyJoined: false, ConfirmationSent: true), cancellationToken);

    public Task<WaitlistConfirmResult> ConfirmAsync(string token, CancellationToken cancellationToken) =>
        Load(new WaitlistConfirmResult(Confirmed: true, SamplePosition), cancellationToken);

    public Task UnsubscribeAsync(string token, CancellationToken cancellationToken) => Load(true, cancellationToken);

    private async Task<T> Load<T>(T result, CancellationToken cancellationToken)
    {
        try
        {
            return await scenarioState.Load("landing-waitlist", () => result, () => result, cancellationToken);
        }
        catch (WorkbenchSimulatedException)
        {
            throw new WaitlistException(localizer[nameof(LandingStrings.WaitlistFailed)]);
        }
    }
}
