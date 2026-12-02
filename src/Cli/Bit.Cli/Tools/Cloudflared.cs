using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

/// <summary>
/// cloudflared, which gives bit share its link: a TryCloudflare quick tunnel, which needs no Cloudflare account. bit runs a
/// copy of its own, of this version, from its tools folder.
/// </summary>
public static partial class Cloudflared
{
    public const string Version = "2026.11.2";

    private static readonly Dictionary<string, string> fileSha256 = new(StringComparer.Ordinal)
    {
        ["cloudflared-windows-amd64.exe"] = "555b46c85582461d189cac30d14ad05480d612613801be9f110b8ce08c5b2113",
        ["cloudflared-linux-amd64"] = "56f13335143ec0e22772963290683a84a04114a35ec64cbc794a4d39ff9bb8cf",
        ["cloudflared-linux-arm64"] = "04a7b7f08bce85d56b26ffe1fdbfbb21a074495a363d16f0783c40e25b5c5281",
        ["cloudflared-linux-arm"] = "d219494581180764c6d2454409691bb06879d01b43cdeae12476070a7e4e4762",
        ["cloudflared-darwin-amd64.tgz"] = "6153d9ec629174882a3adbff2f7dc5a24b4f3bdd7ccc38eaa84fba26eb890311",
        ["cloudflared-darwin-arm64.tgz"] = "f6d58eeec91ad1ec5fd1f7e4a587303772929b2625be5d24068033851c36ff55"
    };

    /// <summary>The release's file for this machine. Windows on Arm runs the x64 one, as there is no Arm build for Windows.</summary>
    public static string? ReleaseFile(CliEnvironment environment) => (environment.Os, environment.Architecture) switch
    {
        (HostOs.Windows, Architecture.X64 or Architecture.Arm64) => "cloudflared-windows-amd64.exe",
        (HostOs.Linux, Architecture.X64) => "cloudflared-linux-amd64",
        (HostOs.Linux, Architecture.Arm64) => "cloudflared-linux-arm64",
        (HostOs.Linux, Architecture.Arm) => "cloudflared-linux-arm",
        (HostOs.MacOS, Architecture.X64) => "cloudflared-darwin-amd64.tgz",
        (HostOs.MacOS, Architecture.Arm64) => "cloudflared-darwin-arm64.tgz",
        _ => null
    };

    public static string ReleaseFileUrl(string file) => $"https://github.com/cloudflare/cloudflared/releases/download/{Version}/{file}";

    public static string ExecutablePath(CliEnvironment environment) => Path.Combine(Folder(environment), Version, environment.IsWindows ? "cloudflared.exe" : "cloudflared");

    /// <summary>
    /// The settings bit runs it with, instead of the user's own <c>~/.cloudflared/config.yml</c>, which may name a tunnel of
    /// theirs that a quick tunnel isn't.
    /// </summary>
    public static string ConfigPath(CliEnvironment environment) => Path.Combine(Folder(environment), "config.yml");

    private static string Folder(CliEnvironment environment) => Path.Combine(environment.BitDirectory, "tools", "cloudflared");

    /// <summary>Whether bit's own copy, and the settings it runs with, are in its tools folder.</summary>
    public static bool IsInstalled(CliEnvironment environment) => File.Exists(ExecutablePath(environment)) && File.Exists(ConfigPath(environment));

    /// <summary>
    /// Downloads this version into bit's tools folder, unless it's there already, for bit share, and for bit setup and bit new, which
    /// install it up front so the first bit share needn't wait for it.
    /// </summary>
    /// <param name="progress">Told how much of the download has come in.</param>
    public static async Task<string> EnsureAsync(CliEnvironment environment, HttpMessageHandler handler, CancellationToken cancellationToken, Action<DownloadProgress>? progress = null)
    {
        var executable = ExecutablePath(environment);

        if (File.Exists(executable) is false)
        {
            var file = ReleaseFile(environment) ?? throw new PlatformNotSupportedException($"cloudflared has no build for {environment.Os} on {environment.Architecture}.");
            var url = ReleaseFileUrl(file);
            var content = await VerifiedDownload.GetAsync(handler, url, fileSha256[file], $"cloudflared {Version}", cancellationToken, progress);

            Directory.CreateDirectory(Path.GetDirectoryName(executable)!);
            var download = executable + ".download";

            if (file.EndsWith(".tgz", StringComparison.Ordinal))
            {
                if (await VerifiedDownload.ExtractAsync(content, "cloudflared", download, cancellationToken) is false)
                    throw new InvalidDataException($"{url} has no cloudflared.");
            }
            else
            {
                await File.WriteAllBytesAsync(download, content, cancellationToken);
            }

            VerifiedDownload.Install(download, executable);
        }

        if (File.Exists(ConfigPath(environment)) is false)
        {
            await File.WriteAllTextAsync(ConfigPath(environment), "# bit share runs cloudflared with these settings, rather than the ones in ~/.cloudflared.\nno-autoupdate: true\n", cancellationToken);
        }

        return executable;
    }

    /// <summary>
    /// A quick tunnel to the origin, open to anyone with its link, or only to the email addresses (or <c>*@domain</c>s) in
    /// <paramref name="allowedMail"/>, which Cloudflare asks for and checks with a code, with no account of the user's.
    /// </summary>
    public static ProcessSpec QuickTunnel(CliEnvironment environment, Uri origin, IReadOnlyList<string>? allowedMail = null) => new()
    {
        FileName = ExecutablePath(environment),
        EndsWithBit = true,
        Arguments = ["tunnel", .. Common(environment, origin), .. (allowedMail ?? []).SelectMany(mail => new[] { "--allowed-mail", mail })]
    };

    /// <summary>
    /// A tunnel of the user's own, named after the hostname, on their Cloudflare domain: cloudflared creates it the first
    /// time, adds the hostname's DNS record and runs it, with the account key <c>tunnel login</c> saved.
    /// </summary>
    public static ProcessSpec NamedTunnel(CliEnvironment environment, Uri origin, string hostname) => new()
    {
        FileName = ExecutablePath(environment),
        EndsWithBit = true,
        Arguments = ["tunnel", .. Common(environment, origin), "--origincert", AccountKeyPath(environment), "--name", TunnelName(hostname), "--hostname", hostname]
    };

    /// <summary>cloudflared's own sign-in: it opens Cloudflare in the browser, where the user picks a domain, and saves the account key.</summary>
    public static ProcessSpec Login(CliEnvironment environment) => new()
    {
        FileName = ExecutablePath(environment),
        EndsWithBit = true,
        Arguments = ["tunnel", "login"],
        Timeout = TimeSpan.FromMinutes(15)
    };

    /// <summary>Where <c>tunnel login</c> saves the account key, which only cloudflared reads.</summary>
    public static string AccountKeyPath(CliEnvironment environment) => environment.GetVariable("TUNNEL_ORIGIN_CERT") is { Length: > 0 } path
        ? path
        : Path.Combine(environment.HomeDirectory, ".cloudflared", "cert.pem");

    public static string TunnelName(string hostname) => "bit-share-" + hostname.Replace('.', '-');

    // An https origin on this machine is reached without checking its certificate, which is a development certificate
    // cloudflared doesn't trust on Windows, and the connection never leaves the machine
    private static string[] Common(CliEnvironment environment, Uri origin) =>
        ["--config", ConfigPath(environment), "--no-autoupdate", "--url", origin.GetLeftPart(UriPartial.Authority), .. (origin.Scheme == Uri.UriSchemeHttps && origin.IsLoopback ? new[] { "--no-tls-verify" } : [])];

    /// <summary>Whether the line says the hostname's DNS record couldn't be added, most likely as the name has a record of its own.</summary>
    public static bool IsRouteRefused(string line) => line.Contains("failed to provision routing", StringComparison.OrdinalIgnoreCase);

    /// <summary>The link a line of cloudflared's output announces. Its words are joined by hyphens, which tells it from api.trycloudflare.com in an error.</summary>
    public static string? LinkIn(string line) => LinkRegex().Match(line) is { Success: true } match ? match.Value : null;

    /// <summary>Whether the line says Cloudflare's edge reached cloudflared, from which on the link opens.</summary>
    public static bool IsConnected(string line) => line.Contains("Registered tunnel connection", StringComparison.Ordinal);

    /// <summary>The message of a line cloudflared logs as an error.</summary>
    public static string? ErrorIn(string line) => ErrorRegex().Match(line) is { Success: true } match ? match.Groups["message"].Value.Trim() : null;

    [GeneratedRegex(@"https://[a-z0-9]+(-[a-z0-9]+)+\.trycloudflare\.com", RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"^\S+\s+(ERR|FTL)\s+(?<message>.+)$")]
    private static partial Regex ErrorRegex();
}
