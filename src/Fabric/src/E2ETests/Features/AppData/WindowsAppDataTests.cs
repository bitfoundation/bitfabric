namespace Bit.Fabric.E2ETests.Features.AppData;

[TestClass, TestCategory(TestCategories.Unit)]
public partial class WindowsAppDataTests
{
    private readonly string live = Path.Combine(Path.GetTempPath(), $"bit-fabric-e2e-live-{Guid.NewGuid():N}");
    private readonly string backup = Path.Combine(Path.GetTempPath(), $"bit-fabric-e2e-backup-{Guid.NewGuid():N}");

    [TestCleanup]
    public void DeleteFolders()
    {
        foreach (var folder in (string[])[live, backup])
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void TheWindowsAppsWebView2_Should_BeKnownByEitherProfile_AndProductionsLeftAlone()
    {
        Assert.IsTrue(WindowsAppData.OwnsWebView2UserDataFolder($@"msedgewebview2.exe --user-data-dir=""C:\Users\u\AppData\Local\Bit.Fabric.Client.Windows.{TestSite.Environment}.WebView2\EBWebView"""));
        Assert.IsTrue(WindowsAppData.OwnsWebView2UserDataFolder(@"msedgewebview2.exe --user-data-dir=""C:\Users\u\AppData\Local\Bit.Fabric.Client.Windows.WebView2\EBWebView"""));
        Assert.IsFalse(WindowsAppData.OwnsWebView2UserDataFolder(@"msedgewebview2.exe --user-data-dir=""C:\Users\u\AppData\Local\Bit.Fabric.Client.Windows.Production.WebView2\EBWebView"""));
    }

    [TestMethod]
    public void TheMachinesData_Should_BeBackAfterTheRun_InPlaceOfWhatTheTestsLeft()
    {
        Write(Profile(live), "the user's profile");
        Write(Storage(live), "the user's session");

        WindowsAppData.MoveAside(live, backup);

        Write(Profile(live), "a test's profile");
        Write(Storage(live), "a test's session");
        Write(DefaultProfile(live), "a profile only a test had");

        WindowsAppData.MoveBack(backup, live);

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live)));
        Assert.AreEqual("the user's session", File.ReadAllText(Storage(live)));
        Assert.IsFalse(File.Exists(DefaultProfile(live)));
        Assert.IsFalse(Directory.Exists(backup));
    }

    [TestMethod]
    public void AnItemTheBackupNeverMoved_Should_BeLeftAsItIs()
    {
        Write(Profile(backup), "the user's profile");
        Write(Profile(live), "a test's profile");
        Write(Storage(live), "the user's session, which the backup failed to move");

        WindowsAppData.MoveBack(backup, live);

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live)));
        Assert.AreEqual("the user's session, which the backup failed to move", File.ReadAllText(Storage(live)));
    }

    [TestMethod]
    public void ARestoreThatStoppedHalfWay_Should_BeFinished_WithoutTouchingWhatIsBack()
    {
        Write(Profile(live), "the user's profile");
        Write(Storage(backup), "the user's session");
        Write(Storage(live), "a test's session");

        WindowsAppData.MoveBack(backup, live);

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live)));
        Assert.AreEqual("the user's session", File.ReadAllText(Storage(live)));
    }

    [TestMethod]
    public void DataTheRestoreDoesNotKnow_Should_StayInTheBackup()
    {
        Write(Profile(backup), "the user's profile");
        Write(Path.Combine(backup, "Unknown.WebView2", "Preferences"), "somebody's data");

        Assert.ThrowsExactly<IOException>(() => WindowsAppData.MoveBack(backup, live));

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live)));
        Assert.AreEqual("somebody's data", File.ReadAllText(Path.Combine(backup, "Unknown.WebView2", "Preferences")));
    }

    private static string Profile(string root) => Path.Combine(root, WindowsAppData.WebView2FolderNames[0], "EBWebView", "Local State");

    private static string DefaultProfile(string root) => Path.Combine(root, WindowsAppData.WebView2FolderNames[1], "EBWebView", "Local State");

    private static string Storage(string root) => Path.Combine(root, "IsolatedStorage", "x1", "y2", $"{IPlaywrightExtensions.WindowsExecutableName}.storage.json");

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
