namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>
/// What the Windows app remembers: WindowsStorageService's isolated storage file (access token, culture, consent answer)
/// and the WebView2 profile. Every launch clears it, so the machine's own data - a signed-in session - is moved aside
/// before the first clear and moved back at the end of the run. The storage file is found by its name, so the
/// Production app's is moved aside and back too.
/// </summary>
public static class WindowsAppData
{
    private static readonly string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    /// <summary>Next to the data itself, so backing up and restoring are renames rather than copies.</summary>
    private static readonly string backupRoot = Path.Combine(localAppData, "Bit.Fabric.E2ETests.WindowsAppDataBackup");

    private static readonly Lock backUpLock = new();

    private static bool backedUp;

    /// <summary>Where the Velopack setup installs the app: <c>%LocalAppData%\&lt;app id&gt;</c>.</summary>
    public static string InstallFolder => Path.Combine(localAppData, TestSite.AppId);

    /// <summary>The executable of the installed release, as Velopack's own shim starts it.</summary>
    public static string InstalledExecutable => Path.Combine(InstallFolder, "current", $"{IPlaywrightExtensions.WindowsExecutableName}.exe");

    /// <summary>
    /// Once per run, with every bit Fabric Windows app stopped. An item already in the backup is left alone: it is the
    /// real data, from a run that died before restoring, while what sits in its place now is a test's.
    /// </summary>
    public static void BackUpOnce()
    {
        lock (backUpLock)
        {
            if (backedUp)
                return;

            foreach (var path in Paths())
            {
                var backup = Path.Combine(backupRoot, Path.GetRelativePath(localAppData, path));

                if (Path.Exists(backup))
                    continue;

                Directory.CreateDirectory(Path.GetDirectoryName(backup)!);

                if (Directory.Exists(path))
                    Directory.Move(path, backup);
                else
                    File.Move(path, backup);
            }

            backedUp = true;
        }
    }

    /// <summary>
    /// Drops what the tests left and moves the backup back - whichever run took it. Kills the apps only when there is
    /// a backup, so a stage that never launched one leaves the machine's apps running.
    /// </summary>
    public static void Restore()
    {
        if (Directory.Exists(backupRoot) is false)
            return;

        IPlaywrightExtensions.StopWindowsApps();

        Clear();

        MoveBack(backupRoot, localAppData);

        Directory.Delete(backupRoot, recursive: true);
    }

    /// <summary>The counterpart of the Android launch's <c>pm clear</c>. Best effort - what it cannot delete, the app recreates.</summary>
    public static void Clear()
    {
        foreach (var path in Paths())
        {
            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, recursive: true);
                else
                    File.Delete(path);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    /// <summary>
    /// The WebView2 profiles of the app: the one named after its environment, <c>Bit.Fabric.Client.Windows.Test.WebView2</c>,
    /// and WebView2's default, named after the executable alone, that releases before it share with the Production app.
    /// </summary>
    public static string[] WebView2FolderNames =>
    [
        $"{IPlaywrightExtensions.WindowsExecutableName}.{TestSite.Environment}.WebView2",
        $"{IPlaywrightExtensions.WindowsExecutableName}.WebView2"
    ];

    /// <summary>The WebView2 profile the app keeps under its environment's name.</summary>
    public static string WebView2UserDataFolder => Path.Combine(localAppData, WebView2FolderNames[0]);

    /// <summary>
    /// Whether a WebView2 process serves the app - its command line carries <c>--user-data-dir=</c> one of
    /// <see cref="WebView2FolderNames"/>. Anything else on the machine is somebody's real browser and is left alone.
    /// </summary>
    public static bool OwnsWebView2UserDataFolder(string? commandLine)
    {
        return string.IsNullOrWhiteSpace(commandLine) is false
               && WebView2FolderNames.Any(name => commandLine.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    private static IEnumerable<string> Paths()
    {
        foreach (var webView2 in WebView2FolderNames.Select(name => Path.Combine(localAppData, name)))
        {
            if (Directory.Exists(webView2))
                yield return webView2;
        }

        // The store's path is hashed out of the assembly's evidence, so it is searched for by the file name
        // WindowsStorageService writes rather than derived from a path.
        var isolatedStorage = Path.Combine(localAppData, "IsolatedStorage");

        if (Directory.Exists(isolatedStorage) is false)
            yield break;

        foreach (var store in Directory.EnumerateFiles(isolatedStorage, $"{IPlaywrightExtensions.WindowsExecutableName}.storage.json", SearchOption.AllDirectories))
            yield return store;
    }

    /// <summary>A folder whose place is free goes back in one rename; one the clear could not fully delete is merged into.</summary>
    private static void MoveBack(string source, string target)
    {
        foreach (var file in Directory.EnumerateFiles(source))
            File.Move(file, Path.Combine(target, Path.GetFileName(file)), overwrite: true);

        foreach (var directory in Directory.EnumerateDirectories(source))
        {
            var targetDirectory = Path.Combine(target, Path.GetFileName(directory));

            if (Directory.Exists(targetDirectory))
                MoveBack(directory, targetDirectory);
            else
                Directory.Move(directory, targetDirectory);
        }
    }
}
