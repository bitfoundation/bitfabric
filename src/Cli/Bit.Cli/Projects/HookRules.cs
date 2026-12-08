using System.Text.RegularExpressions;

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

    /// <summary>A line that starts with the private marker, alone or after a comment opener, such as @* bit:private *@.</summary>
    public static bool IsPrivateMarker(string line) => line.Contains("bit:private", StringComparison.Ordinal) && PrivateMarkerRegex().IsMatch(line);

    /// <summary>
    /// The paths of the repository's .gitleaks.toml allowlist, which gitleaks reads too and .github/secret_scanning.yml
    /// repeats: the files the secrets checks leave alone, such as appsettings.Development.json. Empty without the file.
    /// </summary>
    public static IReadOnlyList<Regex> Allowlist(string repositoryRoot)
    {
        var file = Path.Combine(repositoryRoot, ".gitleaks.toml");

        if (File.Exists(file) is false)
            return [];

        string text;

        try
        {
            text = File.ReadAllText(file);
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return [];
        }

        var tables = TomlTableRegex().Matches(text).Select(match => (match.Index, Name: match.Groups["name"].Value)).ToList();
        var allowed = new List<Regex>();

        foreach (Match paths in TomlPathsRegex().Matches(text))
        {
            var table = tables.LastOrDefault(t => t.Index < paths.Index).Name;

            if (table is not ("allowlist" or "allowlists"))
                continue;

            foreach (var pattern in TomlStrings(text, paths.Index + paths.Length))
            {
                try
                {
                    allowed.Add(new Regex(pattern, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(200)));
                }
                catch (ArgumentException)
                {
                }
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

    /// <summary>The strings of a TOML array that starts at <paramref name="start"/>, until its closing bracket.</summary>
    private static IEnumerable<string> TomlStrings(string text, int start)
    {
        var position = start;

        while (position < text.Length)
        {
            var c = text[position];

            if (c is ']')
                yield break;

            if (c is '#')
            {
                var end = text.IndexOf('\n', position);
                position = end < 0 ? text.Length : end + 1;
                continue;
            }

            if (text.AsSpan(position).StartsWith("'''"))
            {
                var end = text.IndexOf("'''", position + 3, StringComparison.Ordinal);

                if (end < 0)
                    yield break;

                yield return text[(position + 3)..end];
                position = end + 3;
                continue;
            }

            if (c is '\'')
            {
                var end = text.IndexOf('\'', position + 1);

                if (end < 0)
                    yield break;

                yield return text[(position + 1)..end];
                position = end + 1;
                continue;
            }

            if (c is '"')
            {
                var value = new System.Text.StringBuilder();
                position++;

                while (position < text.Length && text[position] is not '"')
                {
                    if (text[position] is '\\' && position + 1 < text.Length)
                    {
                        position++;
                    }

                    value.Append(text[position++]);
                }

                yield return value.ToString();
                position++;
                continue;
            }

            position++;
        }
    }

    // One pass for every kind, each a token with a prefix of its own that leaves little room for a false alarm
    [GeneratedRegex(
        @"(?<pem>-----BEGIN (?:[A-Z0-9]+ )*PRIVATE KEY(?: BLOCK)?-----(?:\\r)?\\n[A-Za-z0-9+/=]{64})" +
        @"|(?<aws>\b(?:AKIA|ASIA|ABIA|ACCA)[A-Z2-7]{16}\b)" +
        @"|(?<github>\b(?:gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9]{22}_[A-Za-z0-9]{59})\b)" +
        @"|(?<gitlab>\bglpat-[A-Za-z0-9_-]{20}\b)" +
        @"|(?<slack>\bxox[baprs]-[0-9]{9,13}-[0-9A-Za-z-]{10,})" +
        @"|(?<openai>\bsk-(?:proj-|svcacct-|admin-)?[A-Za-z0-9_-]{20,}T3BlbkFJ[A-Za-z0-9_-]{20,})" +
        @"|(?<anthropic>\bsk-ant-(?:api03|admin01)-[A-Za-z0-9_-]{80,})" +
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

    [GeneratedRegex(@"^\s*(?:(?:@\*|<!--|/[/*]+|#+|--|;+|'|::|[Rr][Ee][Mm]\b)\s*)?bit:private\b")]
    private static partial Regex PrivateMarkerRegex();

    [GeneratedRegex(@"^\s*\[\[?\s*(?<name>[A-Za-z0-9_.-]+)\s*\]\]?", RegexOptions.Multiline)]
    private static partial Regex TomlTableRegex();

    [GeneratedRegex(@"^\s*paths\s*=\s*\[", RegexOptions.Multiline)]
    private static partial Regex TomlPathsRegex();
}
