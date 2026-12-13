namespace Bit.Fabric.E2ETests.Features.Realtime;

/// <summary>Not parallelized: every test runs on the one connected device or emulator.</summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidRealtimeProfileTests : RealtimeProfileTestsBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();

    [TestMethod]
    public async Task AProfilePictureChangedInTheBrowser_Should_ShowInTheAndroidAppAtOnce()
    {
        await AProfilePictureChange_Should_ReachTheUsersOtherSession(theAppUploads: false);
    }
}
