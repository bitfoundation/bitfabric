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

    /// <summary>
    /// Held by the one test run whose backup it is, from the backup to the restore, so another run on the machine - a stage
    /// that never launches the app included - neither clears nor restores the data under it. Windows lets go of it when
    /// a run dies, and the next run restores what that one left.
    /// </summary>
    private static readonly string ownershipPath = $"{backupRoot}.lock";

    /// <summary>The file a backup gets once it holds every item the machine had.</summary>
    private const string complete = "complete";

    private static readonly Lock backUpLock = new();

    private static FileStream? ownership;

    private static bool backedUp;

    /// <summary>Where the Velopack setup installs the app: <c>%LocalAppData%\&lt;app id&gt;</c>.</summary>
    public static string InstallFolder => Path.Combine(localAppData, TestSite.AppId);

    /// <summary>The executable of the installed release, as Velopack's own shim starts it.</summary>
    public static string InstalledExecutable => Path.Combine(InstallFolder, "current", $"{IPlaywrightExtensions.WindowsExecutableName}.exe");

    /// <summary>Once per run, with every bit Fabric Windows app stopped.</summary>
    public static void BackUpOnce()
    {
        lock (backUpLock)
        {
            if (backedUp)
                return;

            if (TryTakeOwnership() is false)
                throw new InvalidOperationException($"Another test run on this machine has the Windows app's data moved aside ({ownershipPath}), and one run at a time launches the app.");

            MoveAside(localAppData, backupRoot);

            backedUp = true;
        }
    }

    /// <summary>
    /// Drops what the tests left and moves the backup back - whichever run took it, unless another run still holds it.
    /// Kills the apps only when there is a backup, so a stage that never launched one leaves the machine's apps running.
    /// </summary>
    public static void Restore()
    {
        lock (backUpLock)
        {
            try
            {
                if (Directory.Exists(backupRoot) is false || TryTakeOwnership() is false)
                    return;

                IPlaywrightExtensions.StopWindowsApps();

                MoveBack(backupRoot, localAppData);

                backedUp = false;
            }
            finally
            {
                ownership?.Dispose();
                ownership = null;
            }
        }
    }

    /// <summary>
    /// Moves each item of <paramref name="liveRoot"/> into <paramref name="backupFolder"/>, then marks the backup
    /// <see cref="complete"/>. An item already in the backup is left alone: it is the real data, from a run that died before
    /// restoring, while what sits in its place now is a test's.
    /// </summary>
    internal static void MoveAside(string liveRoot, string backupFolder)
    {
        foreach (var path in Paths(liveRoot).ToArray())
        {
            var backup = Path.Combine(backupFolder, Path.GetRelativePath(liveRoot, path));

            if (Path.Exists(backup))
                continue;

            Directory.CreateDirectory(Path.GetDirectoryName(backup)!);

            if (Directory.Exists(path))
                Directory.Move(path, backup);
            else
                File.Move(path, backup);
        }

        Directory.CreateDirectory(backupFolder);
        File.WriteAllText(Path.Combine(backupFolder, complete), string.Empty);
    }

    /// <summary>
    /// Puts each item of <paramref name="backupFolder"/> back in its place in <paramref name="liveRoot"/>, in one rename. A
    /// <see cref="complete"/> backup holds all the machine had, so whatever of the app's is in its place first is the tests',
    /// and goes; the mark goes with it, as from then on what is in place may be the machine's again. Without it only what the
    /// backup holds is touched: an item a failed backup never moved stays as it is, and one already back is no longer in the
    /// backup, so a restore that stopped half way is finished by the next.
    /// </summary>
    internal static void MoveBack(string backupFolder, string liveRoot)
    {
        var completeMark = Path.Combine(backupFolder, complete);

        if (File.Exists(completeMark))
        {
            Clear(liveRoot);
            File.Delete(completeMark);
        }

        foreach (var saved in Paths(backupFolder).ToArray())
        {
            var live = Path.Combine(liveRoot, Path.GetRelativePath(backupFolder, saved));

            Directory.CreateDirectory(Path.GetDirectoryName(live)!);

            if (Directory.Exists(saved))
            {
                if (Directory.Exists(live))
                    Directory.Delete(live, recursive: true);

                Directory.Move(saved, live);
            }
            else
            {
                File.Move(saved, live, overwrite: true);
            }
        }

        // The folders the storage files sat in. One that still holds a file is not deleted: it is data nothing put back.
        foreach (var folder in Directory.EnumerateDirectories(backupFolder, "*", SearchOption.AllDirectories).OrderByDescending(folder => folder.Length).ToArray())
            Directory.Delete(folder);

        Directory.Delete(backupFolder);
    }

    /// <summary>The counterpart of the Android launch's <c>pm clear</c>. Best effort - what it cannot delete, the app recreates.</summary>
    public static void Clear() => Clear(localAppData);

    private static void Clear(string root)
    {
        foreach (var path in Paths(root).ToArray())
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

    private static bool TryTakeOwnership()
    {
        if (ownership is not null)
            return true;

        try
        {
            ownership = new FileStream(ownershipPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, bufferSize: 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>The app's data under <paramref name="root"/>: <c>%LocalAppData%</c>, or the backup that mirrors it.</summary>
    private static IEnumerable<string> Paths(string root)
    {
        foreach (var webView2 in WebView2FolderNames.Select(name => Path.Combine(root, name)))
        {
            if (Directory.Exists(webView2))
                yield return webView2;
        }

        // The store's path is hashed out of the assembly's evidence, so it is searched for by the file name
        // WindowsStorageService writes rather than derived from a path.
        var isolatedStorage = Path.Combine(root, "IsolatedStorage");

        if (Directory.Exists(isolatedStorage) is false)
            yield break;

        foreach (var store in Directory.EnumerateFiles(isolatedStorage, $"{IPlaywrightExtensions.WindowsExecutableName}.storage.json", SearchOption.AllDirectories))
            yield return store;
    }
}
