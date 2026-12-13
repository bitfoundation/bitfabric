namespace Bit.Fabric.E2ETests.Features.Identity;

[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebSignInTests : SignInTestsBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();
}
