using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Tools;

/// <summary>
/// cloudflared, which gives bit share its link: a TryCloudflare quick tunnel, which needs no Cloudflare account. bit runs a
/// copy of its own, of this version, from its tools folder.
/// </summary>
public static partial class Cloudflared
{
    public const string Version = "2026.12.2";

    /// <summary>Where cloudflared asks for a quick tunnel, which bit share asks itself for one whose visitors sign in.</summary>
    public const string QuickTunnelService = "https://api.trycloudflare.com/tunnel";

    private static readonly Dictionary<string, string> fileSha256 = new(StringComparer.Ordinal)
    {
        ["cloudflared-windows-amd64.exe"] = "6957105acaf646bd45a85f651057bde93738a7124dc41d6324f8abfe530a7264",
        ["cloudflared-linux-amd64"] = "758796d8fdea3c095a6899865e50a7a80b99d12d63a6e0e881ac14dcb1da51c2",
        ["cloudflared-linux-arm64"] = "4dcab96c353485a9b7f3919c2762f2875560553469460c821a696b6f16e2d947",
        ["cloudflared-linux-arm"] = "e175a36a85d351d0eb2078bd1f7b7b1ce65330644ab85ce30849244f4eb60010",
        ["cloudflared-darwin-amd64.tgz"] = "f64432dc7b116f78f70853900cc2bb2fd8bc2d9b38acd704b23dcdce2cacfa97",
        ["cloudflared-darwin-arm64.tgz"] = "9a01239dc2fbdb1af4b7ea7230db612069ae2e6a2ca4466ee70e18b04b7156e3"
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

    /// <summary>A quick tunnel to the origin, open to anyone with its link, with no account of the user's.</summary>
    public static ProcessSpec QuickTunnel(CliEnvironment environment, Uri origin) => new()
    {
        FileName = ExecutablePath(environment),
        EndsWithBit = true,
        Arguments = ["tunnel", .. Common(environment, origin)]
    };

    /// <summary>
    /// Asks TryCloudflare for a quick tunnel whose visitors sign in with a code Cloudflare emails them, as cloudflared's own
    /// --allowed-mail does, for bit share to run with <see cref="SignInTunnel"/> behind its own check of that sign-in.
    /// </summary>
    /// <exception cref="HttpRequestException">TryCloudflare didn't give one.</exception>
    public static async Task<SignInTunnelGrant> RequestSignInTunnelAsync(HttpMessageHandler handler, CancellationToken cancellationToken)
    {
        using var http = new HttpClient(handler, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(15) };
        using var request = new HttpRequestMessage(HttpMethod.Post, QuickTunnelService) { Content = new StringContent("""{"auth_mode":"otp"}""") };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("bit-cli", BuildInfo.Version));

        string body;
        HttpStatusCode status;

        try
        {
            using var response = await http.SendAsync(request, cancellationToken);
            status = response.StatusCode;
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (TaskCanceledException) when (cancellationToken.IsCancellationRequested is false)
        {
            throw new HttpRequestException("TryCloudflare didn't answer in 15 seconds");
        }

        var (grant, errors) = ParseGrant(body);

        if (status is not HttpStatusCode.OK || grant is null)
            throw new HttpRequestException($"TryCloudflare answered {(int)status}{(errors.Count > 0 ? ": " + string.Join("; ", errors) : "")}");

        return grant;
    }

    private static (SignInTunnelGrant? Grant, List<string> Errors) ParseGrant(string body)
    {
        try
        {
            var answer = JsonNode.Parse(body);
            var result = answer?["result"];
            var errors = answer?["errors"]?.AsArray().Select(e => $"[{e?["code"]}] {e?["message"]}").ToList() ?? [];

            if (answer?["success"]?.GetValue<bool>() is not true || errors.Count > 0
                || result?["hostname"]?.GetValue<string>().ToLowerInvariant() is not { } hostname || LinkIn($"https://{hostname}") != $"https://{hostname}"
                || result["id"]?.GetValue<string>() is not { } id || result["account_tag"]?.GetValue<string>() is not { } account || result["secret"]?.GetValue<string>() is not { } secret)
                return (null, errors);

            var token = new JsonObject { ["a"] = account, ["t"] = id, ["s"] = secret }.ToJsonString();
            return (new SignInTunnelGrant(hostname, Convert.ToBase64String(Encoding.UTF8.GetBytes(token))), errors);
        }
        catch (Exception exp) when (exp is JsonException or InvalidOperationException or FormatException)
        {
            return (null, []);
        }
    }

    /// <summary>
    /// The tunnel <see cref="RequestSignInTunnelAsync"/> gave, to the origin, with one connection, as a quick tunnel has. Its token
    /// is in cloudflared's environment, out of its command line.
    /// </summary>
    public static ProcessSpec SignInTunnel(CliEnvironment environment, Uri origin, string token) => new()
    {
        FileName = ExecutablePath(environment),
        EndsWithBit = true,
        Arguments = ["tunnel", .. Common(environment, origin), "--ha-connections", "1", "run"],
        Environment = new Dictionary<string, string?> { ["TUNNEL_TOKEN"] = token }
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

    /// <summary>
    /// Whether the line says Cloudflare refused the tunnel, such as one it no longer has after the computer slept. cloudflared
    /// goes on asking and doesn't end.
    /// </summary>
    public static bool IsRegistrationRefused(string line) => line.Contains("Register tunnel error", StringComparison.Ordinal);

    /// <summary>The message of a line cloudflared logs as an error.</summary>
    public static string? ErrorIn(string line) => ErrorRegex().Match(line) is { Success: true } match ? match.Groups["message"].Value.Trim() : null;

    [GeneratedRegex(@"https://[a-z0-9]+(-[a-z0-9]+)+\.trycloudflare\.com", RegexOptions.IgnoreCase)]
    private static partial Regex LinkRegex();

    [GeneratedRegex(@"^\S+\s+(ERR|FTL)\s+(?<message>.+)$")]
    private static partial Regex ErrorRegex();
}

/// <summary>A quick tunnel whose visitors sign in: its link's name, and the token cloudflared runs it with.</summary>
public sealed record SignInTunnelGrant(string Hostname, string Token);
