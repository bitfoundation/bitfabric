using System.Text.RegularExpressions;
using Tomlyn;
using Tomlyn.Model;

namespace Bit.Cli.Projects;

/// <summary>
/// What the git hooks stop: a file that must not be committed by its path or size, a secret on a line, and a line marked
/// private. Paths are relative to the repository's root, with forward slashes.
/// </summary>
public static partial class HookRules
{
    public const long MaxFileSize = 10 * 1024 * 1024;

    private static readonly string[] envSamples = [".example", ".sample", ".template", ".dist"];

    private static readonly (string Group, string Kind)[] secretKinds =
    [
        ("pem", "a private key"),
        ("aws", "an AWS access key"),
        ("github", "a GitHub token"),
        ("gitlab", "a GitLab token"),
        ("slack", "a Slack token"),
        ("openai", "an OpenAI API key"),
        ("anthropic", "an Anthropic API key"),
        ("google", "a Google API key"),
        ("googleoauth", "a Google OAuth client secret"),
        ("stripe", "a Stripe live key"),
        ("azurestorage", "an Azure Storage account key"),
        ("npm", "an npm token"),
        ("nuget", "a NuGet API key"),
        ("sendgrid", "a SendGrid API key"),
        ("huggingface", "a Hugging Face token"),
        ("telegram", "a Telegram bot token")
    ];

    /// <summary>Why a file must not be committed, by its path alone; null when its path is fine.</summary>
    public static string? ForbiddenPath(string path)
    {
        var parts = path.Split('/');
        var folders = parts[..^1];

        if (folders.Contains(".playwright-mcp", StringComparer.OrdinalIgnoreCase))
            return "a Playwright MCP screenshot or page snapshot";

        if (folders.Contains("aspire-output", StringComparer.OrdinalIgnoreCase))
            return "aspire publish's output, which holds resolved secrets";

        var name = parts[^1].ToLowerInvariant();

        if (name is ".env" || ((name.StartsWith(".env.", StringComparison.Ordinal) || name.EndsWith(".env", StringComparison.Ordinal)) && envSamples.Any(sample => name.EndsWith(sample, StringComparison.Ordinal)) is false))
            return "an environment file, which holds this machine's keys and passwords";

        if (name is "id_rsa" or "id_dsa" or "id_ecdsa" or "id_ed25519")
            return "an SSH private key";

        return Path.GetExtension(name) switch
        {
            ".key" or ".p8" or ".ppk" => "a private key",
            ".pfx" or ".p12" or ".jks" or ".keystore" => "a key store",
            _ => null
        };
    }

    public static string TooLarge(long size) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{size / (1024d * 1024):0.0} MB, over the {MaxFileSize / (1024 * 1024)} MB limit");

    /// <summary>The kind of secret a line holds, such as "a GitHub token"; null when it holds none, or says gitleaks:allow.</summary>
    public static string? Secret(string line)
    {
        if (line.Contains("gitleaks:allow", StringComparison.Ordinal) || SecretRegex().Match(line) is not { Success: true } match)
            return null;

        return secretKinds.First(kind => match.Groups[kind.Group].Success).Kind;
    }

    /// <summary>A line that holds a private key's header with nothing of the key after it, whose base64 may follow on the next line.</summary>
    public static bool IsPrivateKeyHeader(string line) => line.Contains("PRIVATE KEY", StringComparison.Ordinal) && PrivateKeyHeaderRegex().IsMatch(line);

    /// <summary>A line of a private key's base64, as the line after its header.</summary>
    public static bool IsPrivateKeyBody(string line) => PrivateKeyBodyRegex().IsMatch(line);

    /// <summary>A line that may come between a private key's header and its base64: an encrypted key's Proc-Type and DEK-Info, and the empty line after them.</summary>
    public static bool IsPrivateKeyMetadata(string line) => PrivateKeyMetadataRegex().IsMatch(line);

    /// <summary>A line that starts with the private marker, alone or after a comment opener, such as @* bit:private *@.</summary>
    public static bool IsPrivateMarker(string line) => line.Contains("bit:private", StringComparison.Ordinal) && PrivateMarkerRegex().IsMatch(line.TrimStart('\uFEFF'));

    /// <summary>
    /// The paths of the repository's .gitleaks.toml allowlist, which gitleaks reads too and .github/secret_scanning.yml
    /// repeats: the files the secrets checks leave alone, such as the development AppCertificate.key. Empty without the file.
    /// </summary>
    public static IReadOnlyList<Regex> Allowlist(string repositoryRoot, Action<string>? onError = null)
    {
        var file = Path.Combine(repositoryRoot, ".gitleaks.toml");

        if (File.Exists(file) is false)
            return [];

        TomlTable? config;

        try
        {
            config = TomlSerializer.Deserialize<TomlTable>(File.ReadAllText(file));
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or TomlException)
        {
            onError?.Invoke(exp.Message);
            return [];
        }

        IEnumerable<TomlTable> tables = config is null ? [] :
        [
            .. config.TryGetValue("allowlist", out var one) && one is TomlTable table ? [table] : Array.Empty<TomlTable>(),
            .. config.TryGetValue("allowlists", out var many) && many is TomlTableArray array ? array : []
        ];

        var allowed = new List<Regex>();

        foreach (var pattern in tables.SelectMany(t => t.TryGetValue("paths", out var paths) && paths is TomlArray list ? list.OfType<string>() : []))
        {
            try
            {
                allowed.Add(new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)));
            }
            catch (ArgumentException)
            {
            }
        }

        return allowed;
    }

    public static bool IsAllowed(IReadOnlyList<Regex> allowlist, string path) => allowlist.Any(regex =>
    {
        try
        {
            return regex.IsMatch(path);
        }
        catch (RegexMatchTimeoutException)
        {
            return false;
        }
    });

    // One pass for every kind, each a token with a prefix of its own that leaves little room for a false alarm
    [GeneratedRegex(
        @"(?<pem>-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY(?: BLOCK)?-----(?:\\+[rn]|\s)*[A-Za-z0-9+/=]{64})" +
        @"|(?<aws>\b(?:AKIA|ASIA|ABIA|ACCA)[A-Z2-7]{16}\b)" +
        @"|(?<github>\b(?:gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9]{22}_[A-Za-z0-9]{59})\b)" +
        @"|(?<gitlab>\bglpat-[A-Za-z0-9_-]{20,})" +
        @"|(?<slack>\b(?:xox[baprs]-[0-9]{9,13}-[0-9A-Za-z-]{10,}|xapp-[0-9]-[A-Z0-9]+-[0-9]+-[A-Za-z0-9]{10,}))" +
        @"|(?<openai>\bsk-(?:proj-|svcacct-|admin-)?[A-Za-z0-9_-]{20,}T3BlbkFJ[A-Za-z0-9_-]{20,})" +
        @"|(?<anthropic>\bsk-ant-[a-z]{3,8}[0-9]{2}-[A-Za-z0-9_-]{80,})" +
        @"|(?<google>\bAIza[0-9A-Za-z_-]{35}(?![0-9A-Za-z_-]))" +
        @"|(?<googleoauth>\bGOCSPX-[A-Za-z0-9_-]{28}(?![A-Za-z0-9_-]))" +
        @"|(?<stripe>\b[rs]k_live_[0-9A-Za-z]{24,}\b)" +
        @"|(?<azurestorage>AccountKey=[A-Za-z0-9+/]{86}==)" +
        @"|(?<npm>\bnpm_[A-Za-z0-9]{36}\b)" +
        @"|(?<nuget>\boy2[a-z0-9]{43}\b)" +
        @"|(?<sendgrid>\bSG\.[A-Za-z0-9_-]{22}\.[A-Za-z0-9_-]{43}(?![A-Za-z0-9_-]))" +
        @"|(?<huggingface>\bhf_[A-Za-z]{34}\b)" +
        @"|(?<telegram>\b[0-9]{8,10}:AA[A-Za-z0-9_-]{33}(?![A-Za-z0-9_-]))")]
    private static partial Regex SecretRegex();

    [GeneratedRegex(@"-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY(?: BLOCK)?-----[\s""'`,]*$")]
    private static partial Regex PrivateKeyHeaderRegex();

    [GeneratedRegex(@"^[\s""'`]*[A-Za-z0-9+/]{40,}={0,2}[\s""'`,]*$")]
    private static partial Regex PrivateKeyBodyRegex();

    [GeneratedRegex(@"^[\s""'`]*(?:(?:Proc-Type|DEK-Info):.*)?$")]
    private static partial Regex PrivateKeyMetadataRegex();

    [GeneratedRegex(@"^\s*(?:(?:@\*|<!--|/[/*]+|#+|--|;+|'|::|[Rr][Ee][Mm]\b)\s*)?bit:private\b")]
    private static partial Regex PrivateMarkerRegex();
}
