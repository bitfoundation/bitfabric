using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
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

/// <summary>
/// A version the project pins: what, where (a file and its line) and the version it names. <see cref="Framework"/> is the .NET
/// version of the <c>Directory.Packages.props</c> group it is in, as in bit Boilerplate's own, whose groups say
/// <c>Condition="'$(framework)' == 'net10.0'"</c>; null for a pin every .NET version shares.
/// </summary>
public sealed record Pin(PinKind Kind, string Name, string Current, string File, int Line)
{
    public string? Framework { get; init; }
}

/// <summary>
/// A pin with a newer version out, and the places that pin it. When a hold skips the newest, <paramref name="Newest"/> is the
/// newest it doesn't skip and <paramref name="HeldBack"/> the skipped one. <see cref="Cap"/> is the package cap of bit
/// Boilerplate it moved no higher than, <see cref="Advisory"/> the advisory that moved it past that cap, a hold or
/// <see cref="Outdated.MinimumAge"/>, and <see cref="TooNew"/> the newest version, which isn't that old yet.
/// </summary>
public sealed record OutdatedPin(PinKind Kind, string Name, string Current, string Newest, IReadOnlyList<Pin> Places, Hold? Hold = null, string? HeldBack = null)
{
    public bool IsOutdated => VersionOrder.Compare(Newest, Current) > 0;

    public string? Cap { get; init; }

    public string? Advisory { get; init; }

    public TooNew? TooNew { get; init; }
}

/// <summary>A version published less than <see cref="Outdated.MinimumAge"/> ago, which bit outdated offers once it is that old.</summary>
public sealed record TooNew(string Version, DateTimeOffset Published)
{
    public DateTimeOffset OfferedFrom => Published + Outdated.MinimumAge;
}

/// <summary>
/// A version the dependency update skips on purpose, as a row of <c>.github/dependency-holds.md</c>: the package (<c>*</c>
/// matches any part of its name), the one version that failed, where it applies (a folder from the one that holds .github, a
/// .NET version such as <c>net10.0</c>, or empty for everywhere) and why. Only that version is skipped: a newer one is tried
/// again, and once the pin is past it, the row is obsolete. A vulnerable version is never kept by one.
/// </summary>
public sealed record Hold(string Package, string Skip, string? In, string Why, string File, int Line)
{
    /// <summary>Whether it applies to a pin. <paramref name="framework"/> is the project's .NET version, for a pin every one shares.</summary>
    public bool Covers(Pin pin, string root, string? framework) =>
        Regex.IsMatch(pin.Name, $"^{Regex.Escape(Package).Replace(@"\*", ".*", StringComparison.Ordinal)}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
        && In switch
        {
            null or "" => true,
            var dotnet when Outdated.IsFramework(dotnet) => string.Equals(pin.Framework ?? framework, dotnet, StringComparison.OrdinalIgnoreCase),
            var folder => ProjectProcesses.IsUnder(pin.File, Path.GetFullPath(Path.Combine(root, folder)))
        };
}

/// <summary>The bit Boilerplate version a project was made with, and its .NET version, as its bit.json records them.</summary>
public sealed record ProjectTemplate(string Version, string Framework);

/// <summary>
/// bit outdated: reads the versions a project pins, in its own files, and asks each one's registry for the newest: NuGet
/// packages and MSBuild SDKs from nuget.org, npm packages from the npm registry, GitHub Actions from GitHub's releases and the
/// .NET SDK from Microsoft's release index. A stable pin moves to the newest stable, whatever its major; a pin on a
/// prerelease moves to the newest prerelease until a newer stable is out, then to that stable, and a version that doesn't
/// support the project's .NET version is passed over. bit platform's own packages (<c>Bit.*</c>) move to the newest version bit
/// Fabric lists, a prerelease included (See <see cref="ReleaseCatalog"/>). In a project bit Boilerplate made, the packages it
/// brought move no higher than its version's package caps (See <see cref="PackageCaps"/>), so a newer one comes with the next
/// bit Boilerplate; a vulnerable version moves to the nearest one that isn't, even past them, and a pin no advisory covers
/// never moves onto one that is (See <see cref="NuGetAudit"/>).
/// Any other package's version is offered once it is <see cref="MinimumAge"/> old.
/// </summary>
public sealed partial class Outdated(CliServices cli, string folder)
{
    /// <summary>
    /// How long ago a version must have been published before bit outdated offers it, the same week as the min-release-age of
    /// bit Boilerplate's .npmrc files and the minPublishAgeHours of its nuget.config: a version published from a maintainer's
    /// stolen token is mostly found and removed within days. bit platform's own packages and a move off a vulnerable version
    /// don't wait.
    /// </summary>
    public static readonly TimeSpan MinimumAge = TimeSpan.FromDays(7);

    /// <summary>How many versions, newest first, bit outdated reads the dates of before it leaves a pin where it is.</summary>
    private const int AgeLookups = 10;

    /// <summary>Whether the last <see cref="FindAsync"/> left bit platform's packages unchecked, as bit Fabric couldn't be reached.</summary>
    public bool MissedBitPlatform { get; private set; }

    /// <summary>The bit Boilerplate version and .NET version the last <see cref="FindAsync"/> took the package caps of; null for none.</summary>
    public ProjectTemplate? Template { get; private set; }

    /// <summary>What bit Fabric answered for <see cref="Template"/>'s package caps. Without them, no NuGet package was checked.</summary>
    public PackageCapsAnswer? CapsAnswer { get; private set; }

    /// <summary>The holds the last <see cref="FindAsync"/> found every pin past, whose rows can go.</summary>
    public IReadOnlyList<Hold> ObsoleteHolds { get; private set; } = [];

    /// <summary>How many newer versions bit outdated reads a package's .NET versions of before it leaves the pin where it is.</summary>
    private const int FrameworkLookups = 5;

    /// <summary>Where a repository keeps the versions it holds back on purpose, next to its workflows.</summary>
    public const string HoldsFile = "dependency-holds.md";

    /// <summary>The name the .NET SDK goes by in bit outdated and in a hold.</summary>
    public const string SdkName = "dotnet-sdk";

    private const int Parallel = 12;

    private static readonly string[] skippedFolders = ["bin", "obj", "node_modules", ".git", ".vs", "artifacts"];

    /// <summary>The pins of the project's own files, not those of build output, of what git ignores or of a working tree inside it.</summary>
    public async Task<IReadOnlyList<Pin>> ReadPinsAsync(CancellationToken cancellationToken, bool includeGitHubFolderAbove = true)
    {
        var leftOut = await LeftOutPaths.ReadAsync(cli, folder, cancellationToken);
        var pins = new List<Pin>();

        foreach (var file in Files(folder, leftOut, "*.props", "*.targets", "*.csproj", "*.fsproj", "dotnet-tools.json", "global.json", "package.json"))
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
            foreach (var file in Files(workflows, leftOut, "*.yml", "*.yaml"))
            {
                pins.AddRange(ActionPins(file, ReadLines(file)));
            }
        }

        return pins;
    }

    /// <summary>
    /// The holds of <c>.github/dependency-holds.md</c>, the one next to the workflows bit outdated reads: the rows of its table,
    /// <c>| Package | Skip | In | Why |</c>.
    /// </summary>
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

    /// <summary>Whether a value names a .NET version a project targets, such as net10.0.</summary>
    public static bool IsFramework(string value) => FrameworkRegex().IsMatch(value);

    /// <summary>
    /// The bit Boilerplate version and .NET version the nearest bit.json records, at or above the project's folder; null for a
    /// folder bit Boilerplate didn't make, and for the template's own source, whose options are still its placeholders.
    /// </summary>
    public ProjectTemplate? ReadTemplate()
    {
        try
        {
            for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent)
            {
                var file = Path.Combine(current.FullName, ProjectBit.FileName);

                if (File.Exists(file) is false)
                    continue;

                if (TemplateDiff.ReadBitJson(File.ReadAllText(file)) is not { Version: { } version } record
                    || SelfUpdate.IsValidVersion(version.Trim()) is false
                    || record.Options.GetValueOrDefault("framework") is not { } framework
                    || IsFramework(framework) is false
                    || record.Options.Values.Any(v => v.StartsWith("bit-option-", StringComparison.Ordinal)))
                    return null;

                return new ProjectTemplate(version.Trim(), framework);
            }
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or ArgumentException)
        {
        }

        return null;
    }

    /// <summary>The folder a hold's In column is relative to: the one that holds the .github folder.</summary>
    public static string HoldsRoot(Hold hold) => Path.GetDirectoryName(Path.GetDirectoryName(hold.File)!)!;

    /// <param name="pins">The pins <see cref="ReadPinsAsync"/> found.</param>
    /// <param name="includePrerelease">Compare stable pins with prereleases too.</param>
    /// <param name="progress">Told how far it got.</param>
    /// <param name="cancellationToken">Ends the lookups.</param>
    /// <param name="holds">The holds <see cref="ReadHolds"/> found.</param>
    /// <param name="newest">
    /// Move the packages bit Boilerplate brought to their newest too, past its package caps, as bit platform's own repositories
    /// do, since bit Fabric and the demos are the first to run a newer one.
    /// </param>
    public async Task<IReadOnlyList<OutdatedPin>> FindAsync(IReadOnlyList<Pin> pins, bool includePrerelease, Action<string> progress, CancellationToken cancellationToken, IReadOnlyList<Hold>? holds = null, bool newest = false)
    {
        using var handler = cli.Http is null ? new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All } : null;
        using var http = new HttpClient(cli.Http ?? handler!, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(30) };
        http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("bit-cli", BuildInfo.Version));

        holds ??= [];
        npmTimes.Clear();
        var nuget = pins.Any(p => p.Kind is PinKind.NuGet);
        Template = newest || nuget is false ? null : ReadTemplate();
        CapsAnswer = null;
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? caps = null;

        if (Template is not null)
        {
            (CapsAnswer, caps) = await PackageCaps.GetAsync(cli, Template.Version, cancellationToken);
        }

        // Without the caps, nothing tells the packages bit Boilerplate brought from the project's own, so no NuGet pin moves.
        var checksNuGet = Template is null || CapsAnswer is PackageCapsAnswer.Found;
        var gitHubToken = await GitHubTokenAsync(cancellationToken);
        using var gate = new SemaphoreSlim(Parallel);
        var groups = pins.Where(p => checksNuGet || p.Kind is not PinKind.NuGet).GroupBy(p => (p.Kind, p.Name, p.Current, p.Framework)).ToList();
        var bitPlatform = groups.Any(g => IsBitPlatform(g.Key.Kind, g.Key.Name));
        var listed = bitPlatform ? await ReleaseCatalog.VersionsAsync(cli, cancellationToken) : null;
        var audit = groups.Any(g => g.Key.Kind is PinKind.NuGet) ? await NuGetAudit.LoadAsync(http, cancellationToken) : null;
        MissedBitPlatform = false;
        var done = 0;

        var results = await Task.WhenAll(groups.Select(async group =>
        {
            await gate.WaitAsync(cancellationToken);

            try
            {
                var (kind, name, current, groupFramework) = group.Key;
                var framework = groupFramework ?? Template?.Framework;
                var cap = kind is PinKind.NuGet && caps is not null && framework is not null && caps.TryGetValue(framework, out var capsOfFramework) && capsOfFramework.TryGetValue(name, out var capped) ? capped : null;
                var ours = cap is null && IsBitPlatform(kind, name);

                if (ours && listed is null)
                {
                    MissedBitPlatform = true;
                    return null;
                }

                var releases = await VersionsAsync(http, kind, name, current, gitHubToken, cancellationToken);
                var versions = releases.Versions;
                var candidates = cap is not null
                    ? [.. versions.Where(v => VersionOrder.Compare(v, cap) <= 0 && (VersionOrder.IsPrerelease(v) is false || VersionOrder.IsPrerelease(cap) || includePrerelease))]
                    : Candidates(versions, current, includePrerelease, ours ? listed : null);

                // A pin no advisory covers never moves onto a version one does, so its move is never a security fix.
                if (kind is PinKind.NuGet && audit is { } safety && safety.AdvisoryFor(name, current) is null)
                {
                    candidates = [.. candidates.Where(v => safety.AdvisoryFor(name, v) is null)];
                }

                var skips = holds.Where(h => group.Any(pin => h.Covers(pin, HoldsRoot(h), Template?.Framework))).ToList();
                var newestOfAll = candidates.Max(VersionOrder.Comparer);
                var target = candidates.Where(v => skips.Any(h => VersionOrder.Compare(h.Skip, v) == 0) is false).Max(VersionOrder.Comparer);
                progress($"Checked {Interlocked.Increment(ref done)} of {groups.Count}");

                // A package of the project's own may leave a .NET version behind in a new major, as EF Core 11 does .NET 10.
                if (cap is null && ours is false && kind is PinKind.NuGet && framework is not null && target is not null && Major(target) != Major(current))
                {
                    target = await SupportedAsync(http, name, current, framework, candidates.Where(v => VersionOrder.Compare(v, target) <= 0 && skips.Any(h => VersionOrder.Compare(h.Skip, v) == 0) is false), cancellationToken);
                }

                target = target is null || VersionOrder.Compare(target, current) < 0 ? current : target;
                TooNew? tooNew = null;

                if (ours is false && releases.SecurityFix is false && VersionOrder.Compare(target, current) > 0)
                {
                    var upToTarget = candidates.Where(v => VersionOrder.Compare(v, target) <= 0 && skips.Any(h => VersionOrder.Compare(h.Skip, v) == 0) is false).ToList();
                    (target, tooNew) = await SettledAsync(http, kind, name, current, upToTarget, releases.Published, cancellationToken);
                }

                var advisory = kind is PinKind.NuGet ? audit?.AdvisoryFor(name, target) : null;

                // A vulnerable version never stays: the nearest one that isn't, past the cap and any hold.
                if (advisory is not null && versions.Where(v => VersionOrder.Compare(v, target) > 0 && audit!.AdvisoryFor(name, v) is null && (VersionOrder.IsPrerelease(v) is false || VersionOrder.IsPrerelease(target))).Min(VersionOrder.Comparer) is { } safe)
                {
                    target = safe;
                }
                else
                {
                    advisory = null;
                }

                // Moving off a pin on a vulnerable version is a security fix too, whatever version it moves to.
                if (advisory is null && kind is PinKind.NuGet && VersionOrder.Compare(target, current) > 0)
                {
                    advisory = audit?.AdvisoryFor(name, current);
                }

                var held = advisory is null && newestOfAll is not null && VersionOrder.Compare(newestOfAll, target) > 0 ? skips.FirstOrDefault(h => VersionOrder.Compare(h.Skip, newestOfAll) == 0) : null;

                // A floating pin such as v5 already takes every version it covers, the ones too new to offer too.
                if (VersionOrder.Covers(current, target))
                {
                    target = current;
                }

                if (tooNew is not null && (VersionOrder.Compare(target, tooNew.Version) >= 0 || VersionOrder.Covers(current, tooNew.Version)))
                {
                    tooNew = null;
                }

                if (VersionOrder.Compare(target, current) <= 0 && held is null && tooNew is null)
                    return null;

                return new OutdatedPin(kind, name, current, target, [.. group], held, held is null ? null : newestOfAll) { Cap = cap, Advisory = advisory, TooNew = tooNew };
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

        ObsoleteHolds = [.. holds.Where(h =>
        {
            var covered = pins.Where(p => h.Covers(p, HoldsRoot(h), Template?.Framework)).ToList();
            return covered.Count > 0 && covered.All(p => VersionOrder.Compare(p.Current, h.Skip) > 0);
        })];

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

    private static long Major(string version) => VersionOrder.TryParse(version, out var parsed) ? parsed.Core[0] : -1;

    /// <summary>
    /// The newest of <paramref name="candidates"/> whose package supports <paramref name="framework"/>, by the .NET versions its
    /// nuspec groups its dependencies by; one it can't tell about counts as supported. Null when it read
    /// <see cref="FrameworkLookups"/> of them and none did.
    /// </summary>
    private static async Task<string?> SupportedAsync(HttpClient http, string name, string current, string framework, IEnumerable<string> candidates, CancellationToken cancellationToken)
    {
        foreach (var version in candidates.Where(v => VersionOrder.Compare(v, current) > 0).OrderDescending(VersionOrder.Comparer).Take(FrameworkLookups))
        {
            if (Major(version) == Major(current))
                return version;

            var id = name.ToLowerInvariant();
            var lower = version.ToLowerInvariant();
            using var response = await http.GetAsync($"https://api.nuget.org/v3-flatcontainer/{id}/{lower}/{id}.nuspec", cancellationToken);

            if (response.IsSuccessStatusCode is false || Supports(await response.Content.ReadAsStringAsync(cancellationToken), framework) is not false)
                return version;
        }

        return null;
    }

    /// <summary>
    /// The newest of <paramref name="candidates"/> newer than <paramref name="current"/> published at least <see cref="MinimumAge"/>
    /// ago, else <paramref name="current"/>, and the newest it passed over as too new. An unlisted version is passed over, and one
    /// the registry gives no date for counts as old enough.
    /// </summary>
    private async Task<(string Target, TooNew? TooNew)> SettledAsync(HttpClient http, PinKind kind, string name, string current, IEnumerable<string> candidates, IReadOnlyDictionary<string, DateTimeOffset> published, CancellationToken cancellationToken)
    {
        TooNew? tooNew = null;

        foreach (var version in candidates.Where(v => VersionOrder.Compare(v, current) > 0).OrderDescending(VersionOrder.Comparer).Take(AgeLookups))
        {
            var (date, listed) = published.TryGetValue(version, out var known) ? ((DateTimeOffset?)known, true) : await PublishedAsync(http, kind, name, version, cancellationToken);

            if (listed is false)
                continue;

            if (date is not { } at || DateTimeOffset.UtcNow - at >= MinimumAge)
                return (version, tooNew);

            tooNew ??= new TooNew(version, at);
        }

        return (current, tooNew);
    }

    /// <summary>When a version was published and whether its registry still lists it: NuGet's registration and npm's <c>time</c>.</summary>
    private async Task<(DateTimeOffset? Published, bool Listed)> PublishedAsync(HttpClient http, PinKind kind, string name, string version, CancellationToken cancellationToken)
    {
        switch (kind)
        {
            case PinKind.NuGet:
                {
                    using var leaf = await GetJsonAsync(http, $"https://api.nuget.org/v3/registration5-gz-semver2/{name.ToLowerInvariant()}/{version.ToLowerInvariant()}.json", null, cancellationToken, required: true);

                    if (leaf is null)
                        return (null, true);

                    var listed = leaf.RootElement.TryGetProperty("listed", out var flag) is false || flag.ValueKind is not JsonValueKind.False;
                    return (leaf.RootElement.TryGetProperty("published", out var date) && date.ValueKind is JsonValueKind.String && date.TryGetDateTimeOffset(out var at) ? at : null, listed);
                }
            case PinKind.Npm:
                {
                    var times = await npmTimes.GetOrAdd(name, _ => NpmTimesAsync(http, name, cancellationToken));
                    return (times.TryGetValue(version, out var at) ? at : null, true);
                }
            default:
                return (null, true);
        }
    }

    private readonly ConcurrentDictionary<string, Task<IReadOnlyDictionary<string, DateTimeOffset>>> npmTimes = new(StringComparer.Ordinal);

    /// <summary>The publish time of each version of an npm package, from its full document, as the abbreviated one has none.</summary>
    private static async Task<IReadOnlyDictionary<string, DateTimeOffset>> NpmTimesAsync(HttpClient http, string name, CancellationToken cancellationToken)
    {
        using var document = await GetJsonAsync(http, $"https://registry.npmjs.org/{name.Replace("/", "%2F", StringComparison.Ordinal)}", "application/json", cancellationToken, required: true);

        return document?.RootElement.TryGetProperty("time", out var time) is true && time.ValueKind is JsonValueKind.Object
            ? time.EnumerateObject().Where(t => t.Value.ValueKind is JsonValueKind.String && t.Value.TryGetDateTimeOffset(out _)).ToDictionary(t => t.Name, t => t.Value.GetDateTimeOffset(), StringComparer.Ordinal)
            : new Dictionary<string, DateTimeOffset>();
    }

    /// <summary>
    /// Whether a package's nuspec supports a .NET version: false only when it groups its dependencies by .NET versions alone,
    /// every one newer than <paramref name="framework"/>, as EF Core 11, which is for .NET 11 only; null when it can't tell.
    /// </summary>
    public static bool? Supports(string nuspec, string framework)
    {
        if (FrameworkVersion(framework) is not { } wanted)
            return null;

        var groups = TargetFrameworkRegex().Matches(nuspec).Select(m => m.Groups["tfm"].Value).ToList();
        var dotnets = new List<Version>();

        foreach (var group in groups)
        {
            if (group.Contains("standard", StringComparison.OrdinalIgnoreCase))
                return true;

            if (FrameworkVersion(group) is { } version)
            {
                dotnets.Add(version);
            }
        }

        if (dotnets.Count is 0)
            return null;

        return dotnets.Any(v => v <= wanted);
    }

    /// <summary>The .NET version of a target framework: 10.0 for net10.0, net10.0-android or .NETCoreApp10.0; null for any other.</summary>
    private static Version? FrameworkVersion(string tfm)
    {
        var match = DotnetRegex().Match(tfm);
        return match.Success && Version.TryParse(match.Groups["version"].Value, out var version) && version.Major >= 5 ? version : null;
    }

    /// <summary>
    /// The versions a pin's registry has, the publish dates it gives with them (GitHub's releases and Microsoft's release
    /// index), and whether the newest .NET SDK is a security release.
    /// </summary>
    private sealed record Releases(IReadOnlyList<string> Versions, IReadOnlyDictionary<string, DateTimeOffset> Published, bool SecurityFix = false);

    private static readonly IReadOnlyDictionary<string, DateTimeOffset> noDates = new Dictionary<string, DateTimeOffset>();

    private static async Task<Releases> VersionsAsync(HttpClient http, PinKind kind, string name, string current, string? gitHubToken, CancellationToken cancellationToken)
    {
        switch (kind)
        {
            case PinKind.NuGet:
                {
                    using var document = await GetJsonAsync(http, $"https://api.nuget.org/v3-flatcontainer/{name.ToLowerInvariant()}/index.json", null, cancellationToken);
                    return new(document?.RootElement.TryGetProperty("versions", out var versions) is true ? [.. versions.EnumerateArray().Select(v => v.GetString()).OfType<string>()] : [], noDates);
                }
            case PinKind.Npm:
                {
                    using var document = await GetJsonAsync(http, $"https://registry.npmjs.org/{name.Replace("/", "%2F", StringComparison.Ordinal)}", "application/vnd.npm.install-v1+json", cancellationToken);
                    return new(document?.RootElement.TryGetProperty("versions", out var versions) is true ? [.. versions.EnumerateObject().Select(v => v.Name)] : [], noDates);
                }
            case PinKind.Action:
                {
                    var repository = string.Join('/', name.Split('/').Take(2));
                    using var releases = await GetJsonAsync(http, $"https://api.github.com/repos/{repository}/releases?per_page=100", "application/vnd.github+json", cancellationToken, gitHubToken);
                    var published = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
                    var tags = new List<string>();

                    if (releases?.RootElement.ValueKind is not JsonValueKind.Array)
                        return new([], noDates);

                    foreach (var release in releases.RootElement.EnumerateArray())
                    {
                        if ((release.TryGetProperty("draft", out var draft) && draft.GetBoolean()) || release.GetProperty("tag_name").GetString() is not { } tag || VersionOrder.TryParse(tag, out _) is false)
                            continue;

                        tags.Add(tag);

                        if (release.TryGetProperty("published_at", out var at) && at.ValueKind is JsonValueKind.String && at.TryGetDateTimeOffset(out var date))
                        {
                            published[tag] = date;
                        }
                    }

                    return new(tags, published);
                }
            case PinKind.Sdk:
                {
                    using var index = await GetJsonAsync(http, "https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json", null, cancellationToken);
                    // Its own channel only: moving to the next .NET is the template's upgrade, which bit diff shows
                    var channel = string.Join('.', current.Split('.').Take(2));

                    if (index?.RootElement.TryGetProperty("releases-index", out var releases) is not true
                        || releases.EnumerateArray().FirstOrDefault(r => r.TryGetProperty("channel-version", out var version) && version.GetString() == channel) is not { ValueKind: JsonValueKind.Object } release
                        || release.TryGetProperty("latest-sdk", out var sdk) is false
                        || sdk.GetString() is not { } latest)
                        return new([], noDates);

                    var security = release.TryGetProperty("security", out var fix) && fix.ValueKind is JsonValueKind.True;

                    if (release.TryGetProperty("latest-release-date", out var day) && day.ValueKind is JsonValueKind.String && DateTimeOffset.TryParse(day.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
                        return new([latest], new Dictionary<string, DateTimeOffset> { [latest] = date }, security);

                    return new([latest], noDates, security);
                }
            default:
                return new([], noDates);
        }
    }

    /// <param name="required">Throw when the registry fails, so a date it couldn't give never counts as an old one; a 404 still gives null.</param>
    private static async Task<JsonDocument?> GetJsonAsync(HttpClient http, string url, string? accept, CancellationToken cancellationToken, string? bearer = null, bool required = false)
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

        if (required && response.StatusCode is not HttpStatusCode.NotFound)
        {
            response.EnsureSuccessStatusCode();
        }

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

        var auth = await cli.Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = ["auth", "token"], Timeout = TimeSpan.FromSeconds(10), Quiet = true }, cancellationToken);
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
        string? framework = null;

        for (var i = 0; i < lines.Length; i++)
        {
            // bit Boilerplate's Directory.Packages.props keeps a group per .NET version: Condition="'$(framework)' == 'net10.0'".
            if (ItemGroupRegex().Match(lines[i]) is { Success: true } group)
            {
                framework = group.Groups["condition"].Success && ConditionFrameworkRegex().Match(group.Groups["condition"].Value) is { Success: true } condition ? condition.Groups["framework"].Value : null;
            }

            foreach (Match match in PackageRegex().Matches(lines[i]))
            {
                var name = match.Groups["include"].Success ? match.Groups["include"].Value : match.Groups["include2"].Value;
                var version = match.Groups["version"].Success ? match.Groups["version"].Value : match.Groups["version2"].Value;

                if (IsVersion(version))
                    yield return new Pin(PinKind.NuGet, name, version, file, i + 1) { Framework = framework };
            }

            if (lines[i].Contains("</ItemGroup>", StringComparison.Ordinal))
            {
                framework = null;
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

    private static IEnumerable<string> Files(string root, LeftOutPaths leftOut, params string[] patterns)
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

            foreach (var file in files.Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).Where(file => leftOut.Contains(file) is false))
            {
                yield return file;
            }

            foreach (var child in children.OrderDescending(StringComparer.Ordinal).Where(child => skippedFolders.Contains(Path.GetFileName(child), StringComparer.OrdinalIgnoreCase) is false && ProjectContext.IsWorkingTree(child) is false && leftOut.Contains(child) is false))
            {
                pending.Push(child);
            }
        }
    }

    [GeneratedRegex(@"<Package(?:Reference|Version|Download|GlobalReference)\b(?=[^>]*\bInclude\s*=)(?:[^>]*\bInclude\s*=\s*""(?<include>[^""]+)""[^>]*\bVersion\s*=\s*""(?<version>[^""]+)""|[^>]*\bVersion\s*=\s*""(?<version2>[^""]+)""[^>]*\bInclude\s*=\s*""(?<include2>[^""]+)"")", RegexOptions.CultureInvariant)]
    private static partial Regex PackageRegex();

    [GeneratedRegex(@"<ItemGroup\b(?:[^>]*\bCondition\s*=\s*""(?<condition>[^""]*)"")?", RegexOptions.CultureInvariant)]
    private static partial Regex ItemGroupRegex();

    [GeneratedRegex(@"'\$\(framework\)'\s*==\s*'(?<framework>net\d+\.\d+)'", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ConditionFrameworkRegex();

    [GeneratedRegex(@"^net\d+\.\d+$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex FrameworkRegex();

    [GeneratedRegex(@"targetFramework\s*=\s*""(?<tfm>[^""]+)""", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex TargetFrameworkRegex();

    [GeneratedRegex(@"^(?:net|\.NETCoreApp)(?<version>\d+\.\d+)(?:-.*)?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex DotnetRegex();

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
