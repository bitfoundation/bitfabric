namespace Boilerplate.Tests.Internal.Features.AppData;

/// <summary>
/// How the Windows apps' own data is moved aside for a run and back after it, on folders of the test's own: no app is
/// launched, so these run anywhere.
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public partial class WindowsAppDataBackupTests
{
    private readonly string live = Path.Combine(Path.GetTempPath(), $"boilerplate-e2e-live-{Guid.NewGuid():N}");
    private readonly string backup = Path.Combine(Path.GetTempPath(), $"boilerplate-e2e-backup-{Guid.NewGuid():N}");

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
    public void TheMachinesData_Should_BeBackAfterTheRun_InPlaceOfWhatTheTestsLeft()
    {
        Write(Profile(live, DeployedApps.TodoWindowsAppId), "the user's profile");
        Write(Storage(live, DeployedApps.TodoWindowsAppId), "the user's session");

        WindowsAppData.MoveAside(live, backup);

        Write(Profile(live, DeployedApps.TodoWindowsAppId), "a test's profile");
        Write(Storage(live, DeployedApps.TodoWindowsAppId), "a test's session");
        Write(Profile(live, DeployedApps.SalesWindowsAppId), "a profile only a test had");

        WindowsAppData.MoveBack(backup, live);

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live, DeployedApps.TodoWindowsAppId)));
        Assert.AreEqual("the user's session", File.ReadAllText(Storage(live, DeployedApps.TodoWindowsAppId)));
        Assert.IsFalse(File.Exists(Profile(live, DeployedApps.SalesWindowsAppId)));
        Assert.IsFalse(Directory.Exists(backup));
    }

    [TestMethod]
    public void AnItemTheBackupNeverMoved_Should_BeLeftAsItIs()
    {
        Write(Profile(backup, DeployedApps.TodoWindowsAppId), "the user's profile");
        Write(Profile(live, DeployedApps.TodoWindowsAppId), "a test's profile");
        Write(Storage(live, DeployedApps.TodoWindowsAppId), "the user's session, which the backup failed to move");

        WindowsAppData.MoveBack(backup, live);

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live, DeployedApps.TodoWindowsAppId)));
        Assert.AreEqual("the user's session, which the backup failed to move", File.ReadAllText(Storage(live, DeployedApps.TodoWindowsAppId)));
    }

    [TestMethod]
    public void ARestoreThatStoppedHalfWay_Should_BeFinished_WithoutTouchingWhatIsBack()
    {
        Write(Profile(live, DeployedApps.TodoWindowsAppId), "the user's profile");
        Write(Storage(backup, DeployedApps.TodoWindowsAppId), "the user's session");
        Write(Storage(live, DeployedApps.TodoWindowsAppId), "a test's session");

        WindowsAppData.MoveBack(backup, live);

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live, DeployedApps.TodoWindowsAppId)));
        Assert.AreEqual("the user's session", File.ReadAllText(Storage(live, DeployedApps.TodoWindowsAppId)));
    }

    [TestMethod]
    public void DataTheRestoreDoesNotKnow_Should_StayInTheBackup()
    {
        var unknown = Path.Combine(backup, "Unknown.WebView2", "Preferences");

        Write(Profile(backup, DeployedApps.TodoWindowsAppId), "the user's profile");
        Write(unknown, "somebody's data");

        Assert.ThrowsExactly<IOException>(() => WindowsAppData.MoveBack(backup, live));

        Assert.AreEqual("the user's profile", File.ReadAllText(Profile(live, DeployedApps.TodoWindowsAppId)));
        Assert.AreEqual("somebody's data", File.ReadAllText(unknown));
    }

    private static string Profile(string root, string windowsAppId) => Path.Combine(root, WindowsAppData.WebView2FolderNameOf(windowsAppId), "EBWebView", "Local State");

    private static string Storage(string root, string windowsAppId) => Path.Combine(root, "IsolatedStorage", "x1", "y2", $"{windowsAppId}.storage.json");

    private static void Write(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
