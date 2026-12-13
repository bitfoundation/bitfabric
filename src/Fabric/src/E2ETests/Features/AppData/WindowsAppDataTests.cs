namespace Bit.Fabric.E2ETests.Features.AppData;

[TestClass, TestCategory(TestCategories.Unit)]
public partial class WindowsAppDataTests
{
    [TestMethod]
    public void TheWindowsAppsWebView2_Should_BeKnownByEitherProfile_AndProductionsLeftAlone()
    {
        Assert.IsTrue(WindowsAppData.OwnsWebView2UserDataFolder($@"msedgewebview2.exe --user-data-dir=""C:\Users\u\AppData\Local\Bit.Fabric.Client.Windows.{TestSite.Environment}.WebView2\EBWebView"""));
        Assert.IsTrue(WindowsAppData.OwnsWebView2UserDataFolder(@"msedgewebview2.exe --user-data-dir=""C:\Users\u\AppData\Local\Bit.Fabric.Client.Windows.WebView2\EBWebView"""));
        Assert.IsFalse(WindowsAppData.OwnsWebView2UserDataFolder(@"msedgewebview2.exe --user-data-dir=""C:\Users\u\AppData\Local\Bit.Fabric.Client.Windows.Production.WebView2\EBWebView"""));
    }
}
