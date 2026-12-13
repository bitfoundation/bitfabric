namespace Bit.Fabric.E2ETests.Features.ErrorPages;

/// <summary>Not parallelized: the app runs on the single connected device/emulator.</summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidErrorPageTests : ErrorPageTestsBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();
}
