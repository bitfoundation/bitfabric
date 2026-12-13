namespace Bit.Fabric.E2ETests.Features.Preferences;

/// <summary>Not parallelized: every test runs on the one connected device or emulator.</summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidLanguageAndThemeTests : LanguageAndThemeTestsBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();

    protected override async Task<IPage> Reopen(IPage page)
    {
        var (reopened, stop) = await Playwright.LaunchAndroidApp(TestSite.AndroidAppId!, clearAppData: false);
        RegisterForCleanup(stop);

        return reopened;
    }
}
