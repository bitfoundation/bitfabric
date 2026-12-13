namespace Bit.Fabric.E2ETests.Features.AppData;

/// <summary>
/// The Test app keeps its WebView2 profile under its environment's name, WebView2's default named after its executable,
/// apart from the Production app's on the same machine. The template's suite launches only Production builds, so a build
/// that ignored the environment would pass there and is caught here.
/// </summary>
[TestClass, TestCategory(TestCategories.Windows), DoNotParallelize, Retry(2)]
public partial class WindowsWebView2ProfileTests : AppTestBase
{
    protected override IAppOpener AppOpener => new WindowsAppOpener();

    [TestMethod]
    public async Task TheTestApp_Should_KeepItsWebView2ProfileUnderItsEnvironmentsName()
    {
        await OpenApp();

        var expected = WindowsAppData.WebView2UserDataFolder;
        var used = IPlaywrightExtensions.WindowsAppWebView2UserDataFolder();

        Assert.IsNotNull(used, $"No WebView2 process of the app names its user data folder (--user-data-dir) next to --remote-debugging-port={IPlaywrightExtensions.WindowsCdpPort}.");

        var productVersion = FileVersionInfo.GetVersionInfo(WindowsAppData.InstalledExecutable).ProductVersion;

        Assert.AreEqual(Path.GetFullPath(expected), Path.GetFullPath(used), ignoreCase: true, $"The installed Test app, {productVersion}, runs WebView2 with {used} instead of {expected}.");
        Assert.IsTrue(Directory.Exists(expected), $"WebView2 runs with {expected}, which doesn't exist.");
    }
}
