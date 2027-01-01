using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Workbench.Components;

/// <summary>
/// Base of every Workbench component: the services they all use, the scenario of the view it runs in,
/// and a cancellation token that is cancelled when the component goes away.
/// </summary>
public partial class WorkbenchComponentBase : BlexComponentBase, IAsyncDisposable
{
    [AutoInject] protected IStringLocalizer<WorkbenchStrings> Localizer = default!;
    [AutoInject] protected IStringLocalizer<AppStrings> AppLocalizer = default!;
    [AutoInject] protected IStringLocalizer<LandingStrings> LandingLocalizer = default!;
    [AutoInject] protected NavigationManager NavigationManager = default!;
    [AutoInject] protected WorkbenchScenarioState ScenarioState = default!;
    [AutoInject] protected WorkbenchScenarioReporter ScenarioReporter = default!;
    [AutoInject] protected BlexStatePersistor Persistor = default!;
    [AutoInject] protected WorkbenchStore WorkbenchStore = default!;
    [AutoInject] protected IJSRuntime JSRuntime = default!;
    [AutoInject] protected SnackBarService SnackBarService = default!;
    [AutoInject] protected IAuthorizationService AuthorizationService = default!;

    private CancellationTokenSource? cancellationTokenSource = new();

    [CascadingParameter] protected BitDir? CurrentDir { get; set; }

    [CascadingParameter] protected Task<AuthenticationState> AuthenticationStateTask { get; set; } = default!;

    /// <summary>
    /// Cancelled when the component is disposed, and stays cancelled after it; pass it to loads and delays, and check it
    /// after an await to stop work a gone component started.
    /// </summary>
    protected CancellationToken CurrentCancellationToken => cancellationTokenSource?.Token ?? new CancellationToken(canceled: true);

    /// <summary>The settings of the view this component renders in: device, theme, data state, user and so on.</summary>
    protected WorkbenchScenario Scenario => ScenarioState.Scenario;

    /// <summary>A page's own heading: an h2 under the app's header, which names the page in the h1, and the h1 without it.</summary>
    protected string PageHeadingElement => Scenario.Chrome ? "h2" : "h1";

    protected bool IsPrerendering => RendererInfo.IsInteractive is false;

    /// <summary>Completes once the Blex stores hold what the browser saved for this view; at once while prerendering.</summary>
    protected Task WhenStateRestored() => IsPrerendering ? Task.CompletedTask : Persistor.WhenHydratedAsync();

    /// <summary>The id of the shell's pane this preview is shown in, or null outside a pane.</summary>
    protected string? PaneId => WorkbenchUrls.ReadQuery(NavigationManager.Uri, WorkbenchUrls.PaneQueryKey);

    /// <summary>
    /// Hands a scenario the page changed by itself (a theme or language picked in the app's chrome) to the shell.
    /// <paramref name="isApplied"/> false asks for a reload with the new scenario instead of updating the address in place.
    /// </summary>
    protected Task ReportScenario(WorkbenchScenario scenario, bool isApplied = true) => ScenarioReporter.Report(scenario, isApplied);

    /// <summary>Presses a control of the page once it shows, as a case that starts from a press needs; a screenshot waits for it.</summary>
    protected Task Press(string selector, int timeoutMs = 8000)
        => ScenarioState.Track(JSRuntime.InvokeAsync<bool>("workbench.pressWhenShown", CurrentCancellationToken, selector, timeoutMs).AsTask());

    public virtual async ValueTask DisposeAsync()
    {
        // Let go of the source first, so nothing reads the token of a disposed source while it cancels.
        if (cancellationTokenSource is { } source)
        {
            cancellationTokenSource = null;
            await source.CancelAsync();
            source.Dispose();
        }

        Dispose();

        GC.SuppressFinalize(this);
    }
}
