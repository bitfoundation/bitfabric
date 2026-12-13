namespace Bit.Fabric.E2ETests.Features.Smoke;

/// <summary>
/// Not parallelized: every launch starts the one installed app on the same CDP port. IPlaywrightExtensions lists what a
/// test machine must have installed.
/// </summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsSmokeTests : SmokeTestsBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();
}
