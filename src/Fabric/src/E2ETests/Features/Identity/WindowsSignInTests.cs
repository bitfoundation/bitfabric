namespace Bit.Fabric.E2ETests.Features.Identity;

/// <summary>Not parallelized: every launch starts the one installed app on the same CDP port.</summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsSignInTests : SignInTestsBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();
}
