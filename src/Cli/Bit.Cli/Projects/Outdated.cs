using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

public enum PinKind
{
    NuGet,
    Npm,
    Action,
    Sdk
}

/// <summary>A version the project pins: what, where (a file and its line) and the version it names.</summary>
public sealed record Pin(PinKind Kind, string Name, string Current, string File, int Line);

/// <summary>
/// A pin with a newer version out, and the places that pin it. When a hold covers it, <paramref name="Newest"/> is the newest
/// the hold allows and <paramref name="HeldBack"/> the newer one it holds back.
/// </summary>
public sealed record OutdatedPin(PinKind Kind, string Name, string Current, string Newest, IReadOnlyList<Pin> Places, Hold? Hold = null, string? HeldBack = null)
{
    public bool IsOutdated => VersionOrder.Compare(Newest, Current) > 0;
}

/// <summary>
/// A version held back on purpose, as a row of <c>.github/dependency-holds.md</c>: the package (<c>*</c> matches any part of
/// its name), the version it stays on (a whole version, or a major or major.minor whose newer releases it still takes), the
/// folder it applies to (empty: everywhere) and why. A pin outside that version, like a .NET 11 pin of a package held at 10,
/// isn't held.
/// </summary>
public sealed record Hold(string Package, string HeldAt, string? In, string Why, string File, int Line)
{
    public bool Covers(Pin pin, string root) =>
        Regex.IsMatch(pin.Name, $"^{Regex.Escape(Package).Replace(@"\*", ".*", StringComparison.Ordinal)}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
        && VersionOrder.Within(pin.Current, HeldAt)
        && (In is not { Length: > 0 } folder || ProjectProcesses.IsUnder(pin.File, Path.GetFullPath(Path.Combine(root, folder))));
}

/// <summary>
/// bit outdated: reads the versions a project pins, in its own files, and asks each one's registry for the newest: NuGet
/// packages and MSBuild SDKs from nuget.org, npm packages from the npm registry, GitHub Actions from GitHub's releases and the
/// .NET SDK from Microsoft's release index. A stable pin moves to the newest stable, whatever its major; a pin on a
/// prerelease moves to the newest prerelease until a newer stable is out, then to that stable. bit platform's own packages
/// (<c>Bit.*</c>) move to the newest version bit Fabric lists, a prerelease included (See <see cref="ReleaseCatalog"/>).
/// </summary>
public sealed partial class Outdated(CliServices cli, string folder)
{
    /// <summary>Whether the last <see cref="FindAsync"/> left bit platform's packages unchecked, as bit Fabric couldn't be reached.</summary>
    public bool MissedBitPlatform { get; private set; }

    /// <summary>Where a repository keeps the versions it holds back on purpose, next to its workflows.</summary>
    public const string HoldsFile = "dependency-holds.md";

    /// <summary>The name the .NET SDK goes by in bit outdated and in a hold.</summary>
    public const string SdkName = "dotnet-sdk";

    private const int Parallel = 12;

    private static readonly string[] skippedFolders = ["bin", "obj", "node_modules", ".git", ".vs", "artifacts"];

    public IReadOnlyList<Pin> ReadPins(bool includeGitHubFolderAbove = true)
    {
        var pins = new List<Pin>();

        foreach (var file in Files(folder, "*.props", "*.targets", "*.csproj", "*.fsproj", "dotnet-tools.json", "global.json", "package.json"))
        {
            var name = Path.GetFileName(file);
            var lines = ReadLines(file);

            if (name.Equals("package.json", StringComparison.OrdinalIgnoreCase))
            {
                pins.AddRange(NpmPins(file, lines));
            }
            else if (name.Equals("global.json", StringComparison.OrdinalIgnoreCase))
            {
                pins.AddRange(GlobalJsonPins(file, lines));
            }
            else if (name.Equals("dotnet-tools.json", StringComparison.OrdinalIgnoreCase))
            {
                pins.AddRange(ToolPins(file, lines));
            }
            else
            {
                pins.AddRange(MsBuildPins(file, lines));
            }
        }

        foreach (var workflows in GitHubFolders(includeGitHubFolderAbove))
        {
            foreach (var file in Files(workflows, "*.yml", "*.yaml"))
            {
                pins.AddRange(ActionPins(file, ReadLines(file)));
            }
        }

        return pins;
    }

    /// <summary>The holds of <c>.github/dependency-holds.md</c>, the one next to the workflows bit outdated reads: the rows of its table.</summary>
    public IReadOnlyList<Hold> ReadHolds()
    {
        var holds = new List<Hold>();

        foreach (var github in GitHubFolders(includeAbove: true))
        {
            var file = Path.Combine(github, HoldsFile);
            var lines = ReadLines(file);

            for (var i = 0; i < lines.Length; i++)
            {
                var cells = lines[i].Trim().Trim('|').Split('|').Select(c => c.Trim().Trim('`').Trim()).ToArray();

                if (lines[i].TrimStart().StartsWith('|') is false || cells.Length < 4 || cells[0] is "" or "Package" || cells[0].StartsWith("---", StringComparison.Ordinal) || VersionOrder.TryParse(cells[1], out _) is false)
                    continue;

                holds.Add(new Hold(cells[0], cells[1], cells[2] is "" or "-" ? null : cells[2], string.Join(" | ", cells[3..]), file, i + 1));
            }
        }

        return holds;
    }

    /// <summary>The folder a hold's In column is relative to: the one that holds the .github folder.</summary>
    public static string HoldsRoot(Hold hold) => Path.GetDirectoryName(Path.GetDirectoryName(hold.File)!)!;

    public async Task<IReadOnlyList<OutdatedPin>> FindAsync(IReadOnlyList<Pin> pins, bool includePrerelease, Action<string> progress, CancellationToken cancellationToken, IReadOnlyList<Hold>? holds = null)
    {
        using var http = new HttpClient(cli.Http ?? new SocketsHttpHandler(), disposeHandler: cli.Http is null) { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("bit-cli", BuildInfo.Version));

        var gitHubToken = await GitHubTokenAsync(cancellationToken);
        using var gate = new SemaphoreSlim(Parallel);
        var groups = pins.GroupBy(p => (p.Kind, p.Name, p.Current)).ToList();
        var bitPlatform = groups.Any(g => IsBitPlatform(g.Key.Kind, g.Key.Name));
        var listed = bitPlatform ? await ReleaseCatalog.VersionsAsync(cli, cancellationToken) : null;
        MissedBitPlatform = bitPlatform && listed is null;
        var done = 0;

        var results = await Task.WhenAll(groups.Select(async group =>
        {
            await gate.WaitAsync(cancellationToken);

            try
            {
                var ours = IsBitPlatform(group.Key.Kind, group.Key.Name);

                if (ours && listed is null)
                    return null;

                var versions = await VersionsAsync(http, group.Key.Kind, group.Key.Name, group.Key.Current, gitHubToken, cancellationToken);
                var candidates = Candidates(versions, group.Key.Current, includePrerelease, ours ? listed : null);
                var newest = candidates.Max(VersionOrder.Comparer);
                var hold = holds?.FirstOrDefault(h => group.Any(pin => h.Covers(pin, HoldsRoot(h))));
                progress($"Checked {Interlocked.Increment(ref done)} of {groups.Count}");

                if (newest is null || VersionOrder.Comparer.Compare(newest, group.Key.Current) <= 0 || VersionOrder.Covers(group.Key.Current, newest))
                    return null;

                if (hold is null)
                    return new OutdatedPin(group.Key.Kind, group.Key.Name, group.Key.Current, newest, [.. group]);

                var allowed = candidates.Where(v => VersionOrder.Within(v, hold.HeldAt)).Append(group.Key.Current).Max(VersionOrder.Comparer)!;
                return new OutdatedPin(group.Key.Kind, group.Key.Name, group.Key.Current, allowed, [.. group], hold, VersionOrder.Compare(newest, allowed) > 0 ? newest : null);
            }
            catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException)
            {
                cli.Log.Write($"outdated: {group.Key.Kind} {group.Key.Name}: {exp.Message}");
                return null;
            }
            finally
            {
                gate.Release();
            }
        }));

        return [.. results.OfType<OutdatedPin>().OrderBy(o => o.Kind).ThenBy(o => o.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private static bool IsBitPlatform(PinKind kind, string name) => kind is PinKind.NuGet && ReleaseCatalog.IsBitPlatformPackage(name);

    /// <summary>
    /// The versions a pin may move to. bit platform's: the ones bit Fabric lists, prereleases included. Any other: a stable
    /// pin takes stables (prereleases too with <paramref name="includePrerelease"/>), and a pin on a prerelease takes the
    /// prereleases until a stable newer than it is out, then the stables.
    /// </summary>
    public static IReadOnlyList<string> Candidates(IReadOnlyList<string> versions, string current, bool includePrerelease, IReadOnlyList<string>? listed)
    {
        if (listed is not null)
            return [.. versions.Where(v => ReleaseCatalog.Allows(listed, v))];

        var stables = versions.Where(v => VersionOrder.IsPrerelease(v) is false).ToList();

        if (includePrerelease)
            return versions;

        if (VersionOrder.IsPrerelease(current) && stables.Any(v => VersionOrder.Compare(v, current) > 0) is false)
            return versions;

        return stables;
    }

    private async Task<IReadOnlyList<string>> VersionsAsync(HttpClient http, PinKind kind, string name, string current, string? gitHubToken, CancellationToken cancellationToken)
    {
        switch (kind)
        {
            case PinKind.NuGet:
                {
                    using var document = await GetJsonAsync(http, $"https://api.nuget.org/v3-flatcontainer/{name.ToLowerInvariant()}/index.json", null, cancellationToken);
                    return document?.RootElement.TryGetProperty("versions", out var versions) is true ? [.. versions.EnumerateArray().Select(v => v.GetString()).OfType<string>()] : [];
                }
            case PinKind.Npm:
                {
                    using var document = await GetJsonAsync(http, $"https://registry.npmjs.org/{name.Replace("/", "%2F", StringComparison.Ordinal)}", "application/vnd.npm.install-v1+json", cancellationToken);
                    return document?.RootElement.TryGetProperty("versions", out var versions) is true ? [.. versions.EnumerateObject().Select(v => v.Name)] : [];
                }
            case PinKind.Action:
                {
                    var repository = string.Join('/', name.Split('/').Take(2));
                    using var releases = await GetJsonAsync(http, $"https://api.github.com/repos/{repository}/releases?per_page=100", "application/vnd.github+json", cancellationToken, gitHubToken);
                    var tags = releases?.RootElement.ValueKind is JsonValueKind.Array
                        ? releases.RootElement.EnumerateArray().Where(r => r.TryGetProperty("draft", out var draft) is false || draft.GetBoolean() is false).Select(r => r.GetProperty("tag_name").GetString()).OfType<string>().ToList()
                        : [];

                    return [.. tags.Where(t => VersionOrder.TryParse(t, out _))];
                }
            case PinKind.Sdk:
                {
                    using var index = await GetJsonAsync(http, "https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json", null, cancellationToken);
                    // Its own channel only: moving to the next .NET is the template's upgrade, which bit diff shows
                    var channel = string.Join('.', current.Split('.').Take(2));
                    return index?.RootElement.TryGetProperty("releases-index", out var releases) is true
                        ? [.. releases.EnumerateArray()
                        .Where(r => r.TryGetProperty("channel-version", out var version) && version.GetString() == channel)
                        .Select(r => r.TryGetProperty("latest-sdk", out var sdk) ? sdk.GetString() : null)
                        .OfType<string>()]
                        : [];
                }
            default:
                return [];
        }
    }

    private static async Task<JsonDocument?> GetJsonAsync(HttpClient http, string url, string? accept, CancellationToken cancellationToken, string? bearer = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);

        if (accept is not null)
        {
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        }

        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }

        using var response = await http.SendAsync(request, cancellationToken);

        if (response.IsSuccessStatusCode is false)
            return null;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
    }

    /// <summary>A GitHub token, when one is at hand, for GitHub's api, which takes 60 requests an hour without one.</summary>
    private async Task<string?> GitHubTokenAsync(CancellationToken cancellationToken)
    {
        if ((cli.Environment.GetVariable("GH_TOKEN") ?? cli.Environment.GetVariable("GITHUB_TOKEN")) is { Length: > 0 } token)
            return token;

        if (cli.Runner.FindExecutable("gh") is null)
            return null;

        var auth = await cli.Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = ["auth", "token"], Timeout = TimeSpan.FromSeconds(10) }, cancellationToken);
        return auth.Succeeded && auth.Output.Trim() is { Length: > 0 } fromGh && fromGh.Contains(' ', StringComparison.Ordinal) is false ? fromGh : null;
    }

    private IEnumerable<string> GitHubFolders(bool includeAbove)
    {
        var own = Path.Combine(folder, ".github");

        if (Directory.Exists(own))
        {
            yield return own;
            yield break;
        }

        if (includeAbove is false)
            yield break;

        for (var parent = Directory.GetParent(folder); parent is not null; parent = parent.Parent)
        {
            var github = Path.Combine(parent.FullName, ".github");

            if (Directory.Exists(github))
            {
                yield return github;
                yield break;
            }

            if (Path.Exists(Path.Combine(parent.FullName, ".git")))
                yield break;
        }
    }

    private static IEnumerable<Pin> MsBuildPins(string file, string[] lines)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            foreach (Match match in PackageRegex().Matches(lines[i]))
            {
                var name = match.Groups["include"].Success ? match.Groups["include"].Value : match.Groups["include2"].Value;
                var version = match.Groups["version"].Success ? match.Groups["version"].Value : match.Groups["version2"].Value;

                if (IsVersion(version))
                    yield return new Pin(PinKind.NuGet, name, version, file, i + 1);
            }

            if (SdkAttributeRegex().Match(lines[i]) is { Success: true } sdk && IsVersion(sdk.Groups["version"].Value))
                yield return new Pin(PinKind.NuGet, sdk.Groups["name"].Value, sdk.Groups["version"].Value, file, i + 1);
        }
    }

    private static IEnumerable<Pin> NpmPins(string file, string[] lines)
    {
        var section = false;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];

            if (DependencySectionRegex().IsMatch(line))
            {
                section = true;
                continue;
            }

            if (section && line.Contains('}', StringComparison.Ordinal))
            {
                section = false;
                continue;
            }

            if (section && JsonPairRegex().Match(line) is { Success: true } pair && NpmRangeRegex().Match(pair.Groups["value"].Value) is { Success: true } range)
                yield return new Pin(PinKind.Npm, pair.Groups["name"].Value, range.Groups["version"].Value, file, i + 1);
        }
    }

    private static IEnumerable<Pin> GlobalJsonPins(string file, string[] lines)
    {
        var sdks = false;

        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains("\"msbuild-sdks\"", StringComparison.Ordinal))
            {
                sdks = true;
                continue;
            }

            if (JsonPairRegex().Match(lines[i]) is not { Success: true } pair)
            {
                sdks &= lines[i].Contains('}', StringComparison.Ordinal) is false;
                continue;
            }

            if (sdks && IsVersion(pair.Groups["value"].Value))
            {
                yield return new Pin(PinKind.NuGet, pair.Groups["name"].Value, pair.Groups["value"].Value, file, i + 1);
            }
            else if (pair.Groups["name"].Value == "version" && IsVersion(pair.Groups["value"].Value))
            {
                yield return new Pin(PinKind.Sdk, SdkName, pair.Groups["value"].Value, file, i + 1);
            }
        }
    }

    private static IEnumerable<Pin> ToolPins(string file, string[] lines)
    {
        string? tool = null;

        for (var i = 0; i < lines.Length; i++)
        {
            if (JsonObjectStartRegex().Match(lines[i]) is { Success: true } start && start.Groups["name"].Value is not "tools")
            {
                tool = start.Groups["name"].Value;
            }
            else if (tool is not null && JsonPairRegex().Match(lines[i]) is { Success: true } pair && pair.Groups["name"].Value == "version" && IsVersion(pair.Groups["value"].Value))
            {
                yield return new Pin(PinKind.NuGet, tool, pair.Groups["value"].Value, file, i + 1);
            }
        }
    }

    private static IEnumerable<Pin> ActionPins(string file, string[] lines)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            if (UsesRegex().Match(lines[i]) is not { Success: true } uses)
                continue;

            var reference = uses.Groups["ref"].Value;
            var current = uses.Groups["comment"].Success && VersionOrder.TryParse(uses.Groups["comment"].Value, out _) ? uses.Groups["comment"].Value : reference;

            if (VersionOrder.TryParse(current, out _))
                yield return new Pin(PinKind.Action, uses.Groups["action"].Value, current, file, i + 1);
        }
    }

    private static bool IsVersion(string value) => value.Contains("$(", StringComparison.Ordinal) is false && VersionOrder.TryParse(value, out _);

    private static string[] ReadLines(string file)
    {
        try
        {
            return File.ReadAllLines(file);
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static IEnumerable<string> Files(string root, params string[] patterns)
    {
        var pending = new Stack<string>([root]);

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            string[] files, children;

            try
            {
                files = [.. patterns.SelectMany(pattern => Directory.GetFiles(current, pattern))];
                children = Directory.GetDirectories(current);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var file in files.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal))
            {
                yield return file;
            }

            foreach (var child in children.OrderDescending(StringComparer.Ordinal).Where(child => skippedFolders.Contains(Path.GetFileName(child), StringComparer.OrdinalIgnoreCase) is false))
            {
                pending.Push(child);
            }
        }
    }

    [GeneratedRegex(@"<Package(?:Reference|Version|Download|GlobalReference)\b(?=[^>]*\bInclude\s*=)(?:[^>]*\bInclude\s*=\s*""(?<include>[^""]+)""[^>]*\bVersion\s*=\s*""(?<version>[^""]+)""|[^>]*\bVersion\s*=\s*""(?<version2>[^""]+)""[^>]*\bInclude\s*=\s*""(?<include2>[^""]+)"")", RegexOptions.CultureInvariant)]
    private static partial Regex PackageRegex();

    [GeneratedRegex(@"(?:<Project\b[^>]*\bSdk|<Sdk\b[^>]*\bName)\s*=\s*""(?<name>[A-Za-z][\w.]*)(?:/|""\s+Version\s*=\s*"")(?<version>[\w.\-]+)""", RegexOptions.CultureInvariant)]
    private static partial Regex SdkAttributeRegex();

    [GeneratedRegex(@"""(?:dependencies|devDependencies|optionalDependencies|peerDependencies)""\s*:\s*\{", RegexOptions.CultureInvariant)]
    private static partial Regex DependencySectionRegex();

    [GeneratedRegex(@"^\s*""(?<name>[^""]+)""\s*:\s*""(?<value>[^""]*)""", RegexOptions.CultureInvariant)]
    private static partial Regex JsonPairRegex();

    [GeneratedRegex(@"^\s*""(?<name>[^""]+)""\s*:\s*\{", RegexOptions.CultureInvariant)]
    private static partial Regex JsonObjectStartRegex();

    [GeneratedRegex(@"^[\^~=v]?(?<version>\d+(?:\.\d+){0,3}(?:-[0-9A-Za-z.\-]+)?)$", RegexOptions.CultureInvariant)]
    private static partial Regex NpmRangeRegex();

    [GeneratedRegex(@"^\s*-?\s*uses:\s*(?<action>[A-Za-z0-9_.\-]+/[A-Za-z0-9_.\-]+(?:/[^@\s]+)?)@(?<ref>[^\s#]+)(?:\s*#\s*(?<comment>\S+))?", RegexOptions.CultureInvariant)]
    private static partial Regex UsesRegex();
}

/// <summary>
/// The order of versions as people read them: 1.10 after 1.9, a release after its prereleases, and in a prerelease, numbers
/// as numbers, so 11.0.0-pre-25 comes after 11.0.0-pre-3. A leading v, as in a tag, doesn't count.
/// </summary>
public static partial class VersionOrder
{
    public static IComparer<string> Comparer { get; } = Comparer<string>.Create(Compare);

    /// <summary>Whether a pin to a major or minor version alone, like an action's v5, already takes <paramref name="newer"/>, like v5.2.1.</summary>
    public static bool Covers(string pin, string newer) =>
        TryParse(pin, out var a) && TryParse(newer, out var b) && a.Prerelease.Length == 0 && b.Prerelease.Length == 0
        && a.Core.Length < 3 && a.Core.Length < b.Core.Length && a.Core.SequenceEqual(b.Core.Take(a.Core.Length));

    /// <summary>
    /// Whether a version is one a hold keeps: the held version itself, or for a hold of a major or major.minor alone, any
    /// version of it, so a hold at 13 still takes 13.6.5.
    /// </summary>
    public static bool Within(string version, string held) =>
        TryParse(version, out var a) && TryParse(held, out var b)
        && (b.Core.Length >= 3 || b.Prerelease.Length > 0 ? Compare(version, held) == 0 : a.Core.Take(b.Core.Length).SequenceEqual(b.Core));

    public static bool IsPrerelease(string version) => TryParse(version, out var parsed) && parsed.Prerelease.Length > 0;

    public static bool TryParse(string version, out (long[] Core, string[] Prerelease) parsed)
    {
        parsed = ([], []);

        if (VersionRegex().Match(version.Trim()) is not { Success: true } match)
            return false;

        parsed = ([.. match.Groups["core"].Value.Split('.').Select(long.Parse)], match.Groups["pre"].Success ? PrereleaseParts().Split(match.Groups["pre"].Value).Where(p => p.Length > 0).ToArray() : []);
        return true;
    }

    public static int Compare(string? left, string? right)
    {
        if (left is null || right is null)
            return left is null ? (right is null ? 0 : -1) : 1;

        if (TryParse(left, out var a) is false || TryParse(right, out var b) is false)
            return string.CompareOrdinal(left, right);

        for (var i = 0; i < Math.Max(a.Core.Length, b.Core.Length); i++)
        {
            var compared = (i < a.Core.Length ? a.Core[i] : 0).CompareTo(i < b.Core.Length ? b.Core[i] : 0);

            if (compared != 0)
                return compared;
        }

        if (a.Prerelease.Length == 0 || b.Prerelease.Length == 0)
            return a.Prerelease.Length == b.Prerelease.Length ? 0 : a.Prerelease.Length == 0 ? 1 : -1;

        for (var i = 0; i < Math.Min(a.Prerelease.Length, b.Prerelease.Length); i++)
        {
            var x = a.Prerelease[i];
            var y = b.Prerelease[i];
            var compared = long.TryParse(x, out var xn) && long.TryParse(y, out var yn) ? xn.CompareTo(yn)
                : long.TryParse(x, out _) ? -1
                : long.TryParse(y, out _) ? 1
                : string.CompareOrdinal(x, y);

            if (compared != 0)
                return compared;
        }

        return a.Prerelease.Length.CompareTo(b.Prerelease.Length);
    }

    [GeneratedRegex(@"^v?(?<core>\d+(?:\.\d+){0,3})(?:-(?<pre>[0-9A-Za-z.\-]+))?(?:\+[0-9A-Za-z.\-]+)?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex VersionRegex();

    [GeneratedRegex(@"[.\-]", RegexOptions.CultureInvariant)]
    private static partial Regex PrereleaseParts();
}
