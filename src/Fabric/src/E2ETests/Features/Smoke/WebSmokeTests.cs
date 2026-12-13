namespace Bit.Fabric.E2ETests.Features.Smoke;

[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebSmokeTests : SmokeTestsBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();
}
