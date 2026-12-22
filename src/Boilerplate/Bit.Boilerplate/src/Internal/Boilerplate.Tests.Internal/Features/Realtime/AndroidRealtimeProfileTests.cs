using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Realtime;

/// <summary>
/// The Android app and a browser session of the same user: the app uploads, and the browser's header has to change with
/// no reload. Not parallelized: both apps run on the single connected device/emulator (See AndroidSmokeTests).
/// </summary>
[TestClass, TestCategory(TestCategories.Android), DoNotParallelize, Retry(2)]
public partial class AndroidRealtimeProfileTests : RealtimeProfileTestsBase
{
    protected override IAppOpener AppOpener => new AndroidAppOpener();

    [TestMethod]
    [DataRow(App.Todo, DisplayName = "Todo")]
    [DataRow(App.AdminPanel, DisplayName = "AdminPanel")]
    public async Task AProfileImageChangedInTheAndroidApp_Should_ShowInTheBrowserAtOnce(App app)
    {
        await AProfileImageChangedInTheApp_Should_ReachTheUsersBrowserSession(app);
    }
}
