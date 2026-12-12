using Bit.Cli.Infrastructure;

namespace Bit.Cli.Templates;

public enum Platform
{
    Web,
    Android,
    Ios,
    MacOS,
    Windows,
    Linux
}

public static class Platforms
{
    public static string Name(Platform platform) => platform switch
    {
        Platform.Web => "web",
        Platform.Android => "android",
        Platform.Ios => "ios",
        Platform.MacOS => "macos",
        Platform.Linux => "linux",
        _ => "windows"
    };

    public static string Title(Platform platform) => platform switch
    {
        Platform.Web => "Web",
        Platform.Android => "Android",
        Platform.Ios => "iOS",
        Platform.MacOS => "macOS",
        Platform.Linux => "Linux",
        _ => "Windows"
    };

    public static Platform? Parse(string value) => value.Trim().ToLowerInvariant() switch
    {
        "web" or "wasm" or "blazor" => Platform.Web,
        "android" => Platform.Android,
        "ios" or "iphone" => Platform.Ios,
        "macos" or "mac" or "maccatalyst" => Platform.MacOS,
        "windows" or "win" => Platform.Windows,
        "linux" or "gtk" => Platform.Linux,
        _ => null
    };

    public static IReadOnlyList<Platform> AvailableOn(HostOs os) => os switch
    {
        HostOs.Windows => [Platform.Web, Platform.Android, Platform.Ios, Platform.MacOS, Platform.Windows, Platform.Linux],
        HostOs.MacOS => [Platform.Web, Platform.Android, Platform.Ios, Platform.MacOS, Platform.Linux],
        _ => [Platform.Web, Platform.Android, Platform.Linux]
    };

    public static IReadOnlyList<Platform> RunnableOn(HostOs os) => os switch
    {
        HostOs.Windows => [Platform.Web, Platform.Android, Platform.Windows],
        HostOs.MacOS => [Platform.Web, Platform.Android, Platform.Ios, Platform.MacOS],
        _ => [Platform.Web, Platform.Android, Platform.Linux]
    };

    public const string WebAssemblyWorkload = "wasm-tools";

    public static IReadOnlyList<string> Workloads(IEnumerable<Platform> platforms, HostOs os) => [WebAssemblyWorkload, .. NativeWorkloads(platforms, os)];

    public static IReadOnlyList<string> NativeWorkloads(IEnumerable<Platform> platforms, HostOs os) => BuildsSolution(platforms) ? [MauiWorkload(os)] : [];

    public static string MauiWorkload(HostOs os) => os is HostOs.Linux ? "maui-android" : "maui";

    public static string? MauiTarget(Platform platform) => platform switch
    {
        Platform.Android => "android",
        Platform.Ios => "ios",
        Platform.MacOS => "maccatalyst",
        _ => null
    };

    public static string BuildSupport(IEnumerable<Platform> platforms) => Support(["WebAssembly", .. NativeTitles(platforms)]);

    public static string NativeBuildSupport(IEnumerable<Platform> platforms) => Support(NativeTitles(platforms));

    private static string[] NativeTitles(IEnumerable<Platform> platforms) => [.. platforms.Where(NeedsMaui).Order().Select(Title)];

    private static string Support(string[] names) => $"{(names.Length == 1 ? names[0] : $"{string.Join(", ", names[..^1])} and {names[^1]}")} build support";

    public static bool BuildsSolution(IEnumerable<Platform> platforms) => platforms.Any(NeedsMaui);

    public static bool HasNativeApp(IEnumerable<Platform> platforms) => platforms.Any(p => p is not Platform.Web);

    /// <summary>The Linux app is a plain .NET project on GTK: it needs no workload and builds on its own, without the rest of the solution.</summary>
    private static bool NeedsMaui(Platform platform) => platform is not (Platform.Web or Platform.Linux);

    public static string MauiProject(string projectName) => $"src/Client/{projectName}.Client.Maui/{projectName}.Client.Maui.csproj";

    public static string WindowsProject(string projectName) => $"src/Client/{projectName}.Client.Windows/{projectName}.Client.Windows.csproj";

    public static string LinuxProject(string projectName) => $"src/Client/{projectName}.Client.Linux/{projectName}.Client.Linux.csproj";
}
