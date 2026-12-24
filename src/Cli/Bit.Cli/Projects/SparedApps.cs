namespace Bit.Cli.Projects;

/// <summary>
/// The apps bit leaves running when they are in a folder it deletes on Windows: more than that folder's work runs in each of
/// them, and leaving them costs an empty folder. macOS and Linux delete a folder an app is in, so bit stops no app there.
/// </summary>
internal static class SparedApps
{
    // Not even when they hold a file: WSL, every container or a virtual machine would stop with them
    private static readonly HashSet<string> engines = new(
    [
        "wslhost", "wslrelay", "wslservice",
        "win-sshproxy", "gvproxy",
        "Docker Desktop", "com.docker.backend", "com.docker.build", "Rancher Desktop",
        "vmwp", "vmcompute", "vmms"
    ], StringComparer.OrdinalIgnoreCase);

    // Windows' own shell, which the taskbar and the desktop would go with
    private const string WindowsShell = "explorer";

    private static readonly HashSet<string> shared = new(
    [
        // It stays in the project's folder it was started from, and every other project's app runs on it too
        "emulator", "qemu-system-x86_64", "qemu-system-x86_64-headless", "qemu-system-aarch64", "qemu-system-aarch64-headless", "netsimd",

        // Unlike Chrome and Edge, it stays in the folder it was started from, with every tab and its crash reporter
        "firefox", "crashhelper",

        // An AI agent in the middle of its work
        "claude", "codex", "copilot", "opencode",

        // They may have another project open by now, or changes that aren't saved
        "devenv", "rider64", "idea64", "webstorm64", "studio64", "WINWORD", "EXCEL", "POWERPNT", "Notepad", "notepad++",

        // One process has every tab
        "WindowsTerminal", "wezterm-gui", "ConEmu64",

        // Other projects may use them, and Docker Desktop runs on wsl
        "wsl", "postgres", "mysqld", "mariadbd", "mongod", "redis-server", "sqlservr", "ollama"
    ], StringComparer.OrdinalIgnoreCase);

    public static bool IsEngine(string name) => engines.Contains(name);

    public static bool IsNeverStopped(string name) => IsEngine(name) || string.Equals(name, WindowsShell, StringComparison.OrdinalIgnoreCase);

    /// <summary>Whether bit leaves it running while it's only in the folder. One that holds a file keeps more than an empty folder.</summary>
    public static bool IsSparedInFolder(string name) => IsEngine(name) || shared.Contains(name);
}
