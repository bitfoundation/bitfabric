using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.Realtime;

/// <summary>
/// The Windows app and a browser session of the same user: the app uploads, and the browser's header has to change with
/// no reload. Not parallelized: every Client.Windows app answers on the same CDP port (See WindowsSmokeTests).
/// </summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsRealtimeProfileTests : RealtimeProfileTestsBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();

    [TestMethod]
    [DataRow(App.Todo, DisplayName = "Todo")]
    [DataRow(App.AdminPanel, DisplayName = "AdminPanel")]
    [DataRow(App.Sales, DisplayName = "Sales")]
    public async Task AProfileImageChangedInTheWindowsApp_Should_ShowInTheBrowserAtOnce(App app)
    {
        await AProfileImageChangedInTheApp_Should_ReachTheUsersBrowserSession(app);
    }
}
