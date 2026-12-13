namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>
/// No browser chrome to go back with, so back is the app's own: IdentityHeader's "Back to home". Not parallelized: every
/// launch starts the one installed app on the same CDP port.
/// </summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsTwoFactorBackNavigationTests : TwoFactorBackNavigationTestsBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();

    protected override async Task GoBack(IPage page) => await page.GetByText(AppStrings.BackToHome, new() { Exact = true }).ClickAsync();
}
