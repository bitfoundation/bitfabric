using System.Runtime.InteropServices;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

public static class Oasdiff
{
    public const string Version = "1.43.0";

    private static readonly Dictionary<string, string> archiveSha256 = new(StringComparer.Ordinal)
    {
        ["windows_amd64"] = "f838d85b6619f8e2d057381520ae5d68c601300467d957231d91818b9f971360",
        ["windows_arm64"] = "30f5c6834c45e48a92431b0f4b54a02a5780be7402ab4d1d20467bd0e32f366c",
        ["linux_amd64"] = "bbea2c3c731e5f68fca65d459a239cc8cd55b2e9a0b67322c001c0c2d1ffb4c5",
        ["linux_arm64"] = "486ec62e9bbd2c8e4f4223c873f5bac8348440bfb25e8c0b3cb8046e25745817",
        ["darwin_all"] = "fa712c8034ed9acef1c38c14210369e1e5713ba7d9baadc2a94bf95a99973455"
    };

    public static string? Platform(CliEnvironment environment) => (environment.Os, environment.Architecture) switch
    {
        (HostOs.Windows, Architecture.X64) => "windows_amd64",
        (HostOs.Windows, Architecture.Arm64) => "windows_arm64",
        (HostOs.Linux, Architecture.X64) => "linux_amd64",
        (HostOs.Linux, Architecture.Arm64) => "linux_arm64",
        (HostOs.MacOS, Architecture.X64 or Architecture.Arm64) => "darwin_all",
        _ => null
    };

    public static string ArchiveUrl(string platform) => $"https://github.com/oasdiff/oasdiff/releases/download/v{Version}/oasdiff_{Version}_{platform}.tar.gz";

    public static string ExecutablePath(CliEnvironment environment) => Path.Combine(environment.BitDirectory, "tools", "oasdiff", Version, environment.IsWindows ? "oasdiff.exe" : "oasdiff");

    public static async Task<string> EnsureAsync(CliEnvironment environment, HttpMessageHandler handler, CancellationToken cancellationToken)
    {
        var executable = ExecutablePath(environment);

        if (File.Exists(executable))
            return executable;

        var platform = Platform(environment) ?? throw new PlatformNotSupportedException($"oasdiff has no build for {environment.Os} on {environment.Architecture}.");
        var url = ArchiveUrl(platform);
        var archive = await VerifiedDownload.GetAsync(handler, url, archiveSha256[platform], $"oasdiff {Version}", cancellationToken);

        Directory.CreateDirectory(Path.GetDirectoryName(executable)!);
        var download = executable + ".download";

        if (await VerifiedDownload.ExtractAsync(archive, Path.GetFileName(executable), download, cancellationToken) is false)
            throw new InvalidDataException($"{url} has no {Path.GetFileName(executable)}.");

        VerifiedDownload.Install(download, executable);
        return executable;
    }
}
