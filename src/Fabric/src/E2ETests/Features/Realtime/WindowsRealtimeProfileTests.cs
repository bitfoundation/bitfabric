namespace Bit.Fabric.E2ETests.Features.Realtime;

/// <summary>Not parallelized: every launch starts the one installed app on the same CDP port.</summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsRealtimeProfileTests : RealtimeProfileTestsBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();

    [TestMethod]
    public async Task AProfilePictureChangedInTheBrowser_Should_ShowInTheWindowsAppAtOnce()
    {
        await AProfilePictureChange_Should_ReachTheUsersOtherSession(theAppUploads: false);
    }

    [TestMethod]
    public async Task AProfilePictureChangedInTheWindowsApp_Should_ShowInTheBrowserAtOnce()
    {
        await AProfilePictureChange_Should_ReachTheUsersOtherSession(theAppUploads: true);
    }
}
