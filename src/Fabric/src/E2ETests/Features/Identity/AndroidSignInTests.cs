namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>Not parallelized: every test runs on the one connected device or emulator.</summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidSignInTests : SignInTestsBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();
}
