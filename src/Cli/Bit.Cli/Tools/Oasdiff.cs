using System.Runtime.InteropServices;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

public static class Oasdiff
{
    public const string Version = "1.46.0";

    private static readonly Dictionary<string, string> archiveSha256 = new(StringComparer.Ordinal)
    {
        ["windows_amd64"] = "972b2ebd524e16100839f1e476f4844df4fa2e3ed88ccbabc3e5406eb48a5474",
        ["windows_arm64"] = "0822efec1fb459aef147a976988e7b8c51d680c74af722416115b5ad229af6cd",
        ["linux_amd64"] = "f426537c8798109d096d2b72e63b02bfcc1de03f3b732c215032b872f76b39c9",
        ["linux_arm64"] = "10b4eaab5e1f43021a9963b9087710b0603c430cb14b24c5897568cffce275a9",
        ["darwin_all"] = "a3e21a4d715f4b53ab2cef7cc5c8ec3da5916eefb60c318bf34a829ec0ab05ec"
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
