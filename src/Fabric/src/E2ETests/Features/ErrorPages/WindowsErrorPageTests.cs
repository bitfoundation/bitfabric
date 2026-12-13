namespace Bit.Fabric.E2ETests.Features.ErrorPages;

/// <summary>Not parallelized: every launch starts the one installed app on the same CDP port.</summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsErrorPageTests : ErrorPageTestsBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();
}
