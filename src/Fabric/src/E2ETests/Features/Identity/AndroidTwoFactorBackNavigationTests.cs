namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>
/// Back is Android's back button, which would close the app if the WebView let it through. Not parallelized: every test
/// runs on the one connected device or emulator.
/// </summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidTwoFactorBackNavigationTests : TwoFactorBackNavigationTestsBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();

    /// <summary>The second factor's step focuses its code input, so the keyboard is open here (See PressAndroidBack).</summary>
    protected override async Task GoBack(IPage page) => await Playwright.PressAndroidBack();
}
