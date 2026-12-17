using System.Runtime.InteropServices;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

public static class Oasdiff
{
    public const string Version = "1.42.0";

    private static readonly Dictionary<string, string> archiveSha256 = new(StringComparer.Ordinal)
    {
        ["windows_amd64"] = "c21ac4963a53db2429740608df996ee97a29db91664b5b5fedccbe06ba8560ac",
        ["windows_arm64"] = "5363763cf74782dd95bf5e725e3f4f9374176e681031cc5f061bca38288c3983",
        ["linux_amd64"] = "38e86350eac8a1cb6e0dfe2e87b0fee04ebb44f552e2db693ce7284cbaed9462",
        ["linux_arm64"] = "6a61b7ae41de86fd9b2dcf3ef082ac8394fc1a34e26e6ad9f047578f944d0987",
        ["darwin_all"] = "3c07a587a766a391bbf13cae77458ae41d139280f226ea9df02ec49138e644f8"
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
