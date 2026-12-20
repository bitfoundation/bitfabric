namespace Bit.Fabric.E2ETests.Features.CodeSigning;

/// <summary>The installed Windows app is signed, so Windows trusts it, and names the commit it was built from.</summary>
[TestClass, TestCategory(TestCategories.Windows), TestCategory(TestCategories.ReadOnly), Retry(2)]
public partial class WindowsCodeSigningTests
{
    [TestMethod]
    public void TheExecutable_Should_BeSignedAndNameItsCommit()
    {
        var executable = WindowsAppData.InstalledExecutable;

        if (File.Exists(executable) is false)
            Assert.Inconclusive($"{TestSite.AppId} is not installed on this machine (See {TestSite.WindowsUpdateFeed}{TestSite.AppId}-win-Setup.exe).");

        Assert.IsNotNull(Authenticode.VerifiedSignerOf(executable), $"{executable} has no valid Authenticode signature.");

        var productVersion = FileVersionInfo.GetVersionInfo(executable).ProductVersion ?? "";

        Assert.MatchesRegex(new Regex("^[^+]+\\+[0-9a-f]{7,40}$"), productVersion, $"{executable} has the product version '{productVersion}', which names no commit.");
    }
}
