namespace Bit.Fabric.E2ETests.Features.Preferences;

/// <summary>Not parallelized: every launch starts the one installed app on the same CDP port.</summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsLanguageAndThemeTests : LanguageAndThemeTestsBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();

    /// <summary>Closed and started again with what it stored: the user closing the app, not clearing it.</summary>
    protected override async Task<IPage> Reopen(IPage page)
    {
        var (reopened, stop) = await Playwright.LaunchWindowsApp(clearAppData: false);
        RegisterForCleanup(stop);

        return reopened;
    }
}
