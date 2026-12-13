namespace Bit.Fabric.E2ETests.Features.Realtime;

[TestClass, TestCategory(TestCategories.Web), Retry(2)]
public partial class WebRealtimeProfileTests : RealtimeProfileTestsBase
{
    protected override IAppOpener AppOpener => new WebAppOpener();

    [TestMethod]
    public async Task AProfilePictureChangedInOneBrowser_Should_ShowInAnotherAtOnce()
    {
        await AProfilePictureChange_Should_ReachTheUsersOtherSession(theAppUploads: true);
    }
}
