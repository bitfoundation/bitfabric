namespace Bit.Fabric.E2ETests.Features.Smoke;

[TestClass, TestCategory(TestCategories.Web), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WebSmokeTests : SmokeTestsBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();
}
