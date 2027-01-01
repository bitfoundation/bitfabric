namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// The app's language picker in a view: the language is the view's scenario, so a pick reloads the view in it. The app's
/// cookie would change the Workbench's own language instead, and its reload keeps the view's address as it was.
/// </summary>
public class WorkbenchCultureService(WorkbenchScenarioState scenarioState,
    WorkbenchScenarioReporter scenarioReporter,
    ClientExceptionHandlerBase exceptionHandler,
    Cookie cookie,
    IStringLocalizer<AppStrings> localizer,
    NavigationManager navigationManager,
    PubSubService pubSubService,
    IStorageService storageService)
    : CultureService(exceptionHandler, cookie, localizer, navigationManager, pubSubService, storageService)
{
    // Not the parameter itself, which the base takes too.
    private readonly NavigationManager navigation = navigationManager;

    public override async Task ChangeCulture(string? cultureName, bool isPicked = true)
    {
        if (new Uri(navigation.Uri).AbsolutePath.StartsWith("/preview/", StringComparison.OrdinalIgnoreCase) is false)
        {
            await base.ChangeCulture(cultureName, isPicked);
            return;
        }

        var culture = cultureName is null || cultureName == CultureInfoManager.DefaultCulture.Name ? null : cultureName;

        await scenarioReporter.Report(scenarioState.Scenario with { Culture = culture }, isApplied: false);
    }
}
