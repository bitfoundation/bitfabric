using Boilerplate.Tests.Internal.Infrastructure.Services;

namespace Boilerplate.Tests.Internal.Features.AppData;

/// <summary>
/// A project's Test and Production Windows apps install side by side, so each environment's executable carries its
/// name but Production's, and WebView2's default profile, named after the executable, keeps each app's local storage,
/// AI chat history and caches its own.
/// <para>
/// Not parallelized: every session starts its Client.Windows app on the same CDP port 9222 (see
/// <see cref="Features.Smoke.WindowsSmokeTests"/>).
/// </para>
/// </summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsAppDataTests : AppTestBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();

    [TestMethod]
    public async Task TheWebView2Profile_Should_BeNamedAfterTheAppsExecutable()
    {
        // The launch deletes the profile first, so a folder there now is the one the app just made.
        await OpenApp(App.Todo);

        var profile = WindowsAppData.WebView2UserDataFolderOf(DeployedApps.TodoWindowsAppId);

        Assert.IsTrue(Directory.Exists(profile), $"The Todo app made no WebView2 profile at {profile}.");
    }
}
