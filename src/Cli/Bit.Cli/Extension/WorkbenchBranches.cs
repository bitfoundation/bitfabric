using System.Globalization;
using System.Text;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Extension;

/// <summary>
/// A branch of the project, local or only on a remote, with the boards and pages its Workbench lists at its last commit.
/// <see cref="WorkingTree"/> is the folder it is checked out in, if any.
/// </summary>
public sealed record WorkbenchBranch(string Name, string Commit, string? WorkingTree, bool IsLocal, DateTimeOffset? CommittedAt, IReadOnlyList<WorkbenchBoard> Boards, IReadOnlyList<WorkbenchPage> Pages);

/// <summary>
/// The boards and pages of every branch of the project, the ones on origin that no folder has checked out included, read
/// with git from each branch's last commit, without checking it out or running its Workbench (bitfabric#826). It fetches
/// first, so a branch pushed from another computer shows up too.
/// </summary>
public sealed class WorkbenchBranches(CliServices cli, ExtensionProject project)
{
    /// <summary>How often it fetches, at most, together with every other window and the user's own fetches.</summary>
    public static readonly TimeSpan FetchEvery = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan gitTimeout = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan fetchTimeout = TimeSpan.FromMinutes(2);

    private const string BoardCatalog = "src/Workbench/Infrastructure/Services/WorkbenchBoardCatalog.cs";
    private const string PageCatalog = "src/Workbench/Infrastructure/Services/WorkbenchPageCatalog.cs";
    private const string Strings = "src/Workbench/Resources/WorkbenchStrings";
    private const string WorkbenchFolder = "src/Workbench";

    private readonly SemaphoreSlim reading = new(1, 1);

    /// <summary>What git had for each object, by its id, which never changes.</summary>
    private readonly Dictionary<string, string> blobs = new(StringComparer.Ordinal);

    /// <summary>The boards and pages of each version of the Workbench's folder, in each language.</summary>
    private readonly Dictionary<string, (IReadOnlyList<WorkbenchBoard> Boards, IReadOnlyList<WorkbenchPage> Pages)> lists = new(StringComparer.Ordinal);

    private string? refsRead;
    private IReadOnlyList<WorkbenchBranch> branches = [];

    private Task? fetching;
    private DateTimeOffset fetchedAt = DateTimeOffset.MinValue;

    private string? lastFailure;

    /// <summary>The fetch running now, if any, which a test waits for.</summary>
    public Task Fetching => fetching ?? Task.CompletedTask;

    /// <summary>
    /// Every branch whose Workbench lists a board or a page: the one checked out in this window's folder first, then the others
    /// checked out, the local ones and the ones only on a remote, each newest first. Branches at the same commit are one.
    /// </summary>
    public async Task<IReadOnlyList<WorkbenchBranch>> ReadAsync(CancellationToken cancellationToken)
    {
        if (project.WorkingTree is not { } root)
            return [];

        await reading.WaitAsync(cancellationToken);

        try
        {
            FetchWhenDue(root);

            var language = ExtensionLanguage.Current;
            var refs = await GitAsync(root, ["for-each-ref", "--format=%(objectname)%09%(refname)%09%(committerdate:unix)%09%(worktreepath)", "refs/heads", "refs/remotes"], cancellationToken);

            if (refs is null)
                return branches;

            if (refs + language == refsRead)
                return branches;

            // A git read that failed leaves the branches as last read, and is tried again on the next look.
            if (await ReadBranchesAsync(root, refs, language, cancellationToken) is not { } read)
                return branches;

            branches = read;
            refsRead = refs + language;
            return branches;
        }
        finally
        {
            reading.Release();
        }
    }

    /// <summary>
    /// The branches to list besides the Workbenches: one checked out in a folder whose Workbench runs is left out, since that
    /// one lists its boards and pages as they are now, even before they're committed.
    /// </summary>
    public static IReadOnlyList<WorkbenchBranch> Besides(IReadOnlyList<WorkbenchBranch> branches, IReadOnlyList<RunningWorkbench> running)
        => [.. branches.Where(b => b.WorkingTree is null || running.Any(w => WorkbenchFinder.SameFolder(w.WorkingTree, b.WorkingTree)) is false)];

    /// <summary>The branches with their boards and pages; null when git failed to give one of them.</summary>
    private async Task<IReadOnlyList<WorkbenchBranch>?> ReadBranchesAsync(string root, string refs, string language, CancellationToken cancellationToken)
    {
        var prefix = Prefix(root);
        var listed = new List<(string Commit, string Name, bool IsLocal, DateTimeOffset? At, string? WorkingTree)>();

        foreach (var line in refs.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.TrimEnd('\r').Split('\t');

            if (parts.Length < 4 || parts[1].EndsWith("/HEAD", StringComparison.Ordinal))
                continue;

            var isLocal = parts[1].StartsWith("refs/heads/", StringComparison.Ordinal);
            var name = isLocal ? parts[1]["refs/heads/".Length..] : parts[1]["refs/remotes/".Length..];
            DateTimeOffset? at = long.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var seconds) ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null;

            listed.Add((parts[0], name, isLocal, at, parts[3].Trim() is { Length: > 0 } tree ? tree : null));
        }

        // One branch for each commit, named as the one checked out here, else checked out elsewhere, else local, else remote.
        var commits = listed
            .OrderByDescending(r => WorkbenchFinder.SameFolder(r.WorkingTree, root))
            .ThenByDescending(r => r.WorkingTree is not null)
            .ThenByDescending(r => r.IsLocal)
            .ThenByDescending(r => r.At ?? DateTimeOffset.MinValue)
            .DistinctBy(r => r.Commit)
            .ToList();

        if (commits.Count == 0)
            return [];

        string[] paths = [WorkbenchFolder, BoardCatalog, PageCatalog, $"{Strings}.resx", $"{Strings}.{language}.resx"];
        var objects = await ObjectsAsync(root, [.. commits.SelectMany(c => paths.Select(p => $"{c.Commit}:{prefix}{p}"))], cancellationToken);

        if (objects is null)
            return null;

        var found = new List<WorkbenchBranch>();

        for (var i = 0; i < commits.Count; i++)
        {
            var commit = commits[i];
            var of = objects.Skip(i * paths.Length).Take(paths.Length).ToArray();

            if (of.Length < paths.Length || of[0] is not { } folder || (of[1] is null && of[2] is null))
                continue;

            var key = $"{folder}:{(language is "en" ? "" : language)}";

            if (lists.TryGetValue(key, out var read) is false)
            {
                if (await ReadListsAsync(root, prefix, commit.Commit, of[1], of[2], of[3], language is "en" ? null : of[4], cancellationToken) is not { } fresh)
                    return null;

                lists[key] = read = fresh;
            }

            if (read.Boards.Count + read.Pages.Count > 0)
            {
                found.Add(new WorkbenchBranch(commit.Name, commit.Commit, commit.WorkingTree, commit.IsLocal, commit.At, read.Boards, read.Pages));
            }
        }

        return found;
    }

    private async Task<(IReadOnlyList<WorkbenchBoard> Boards, IReadOnlyList<WorkbenchPage> Pages)?> ReadListsAsync(string root, string prefix, string commit,
        string? boardCatalog, string? pageCatalog, string? strings, string? translated, CancellationToken cancellationToken)
    {
        if (await BlobAsync(root, boardCatalog, cancellationToken) is not { } boardSource
            || await BlobAsync(root, pageCatalog, cancellationToken) is not { } pageSource
            || await BlobAsync(root, strings, cancellationToken) is not { } neutralResx
            || await BlobAsync(root, translated, cancellationToken) is not { } translatedResx)
            return null;

        var boardEntries = WorkbenchCatalogSource.Entries(boardSource);
        var pageEntries = WorkbenchCatalogSource.Entries(pageSource);
        var neutral = WorkbenchCatalogSource.Strings(neutralResx);
        var own = WorkbenchCatalogSource.Strings(translatedResx);
        var references = WorkbenchCatalogSource.References(boardEntries.Concat(pageEntries));
        var constants = references.Count == 0 ? new Dictionary<string, string>() : await ConstantsAsync(root, prefix, commit, references, cancellationToken);

        if (constants is null)
            return null;

        // As the Workbench's localizer names a key: its text in the language, else in English, else the key itself.
        string Text(string key) => own.GetValueOrDefault(key) is { Length: > 0 } text ? text : neutral.GetValueOrDefault(key) is { Length: > 0 } english ? english : key;

        return (WorkbenchCatalogSource.Boards(boardEntries, Text, constants.GetValueOrDefault),
                WorkbenchCatalogSource.Pages(pageEntries, Text, constants.GetValueOrDefault));
    }

    /// <summary>The values of the constants the catalogs name, such as DocsStartBoard.Id, from the Workbench's code at the commit; null when git fails.</summary>
    private async Task<Dictionary<string, string>?> ConstantsAsync(string root, string prefix, string commit, IReadOnlyCollection<string> references, CancellationToken cancellationToken)
    {
        var names = references.Select(r => r[(r.LastIndexOf('.') + 1)..]).Distinct(StringComparer.Ordinal);
        var pattern = $@"const[[:space:]]+string[[:space:]]+({string.Join('|', names)})[[:space:]]*=";

        if (await GitAsync(root, ["grep", "-E", "-I", "--no-color", pattern, commit, "--", $"{prefix}{WorkbenchFolder}"], cancellationToken, nothingFoundIsFine: true) is not { } found)
            return null;

        var constants = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var line in found.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            // <commit>:<path>:<line>
            var rest = line.TrimEnd('\r');

            if (rest.StartsWith(commit + ":", StringComparison.Ordinal))
            {
                rest = rest[(commit.Length + 1)..];
            }

            var colon = rest.IndexOf(':', StringComparison.Ordinal);

            if (colon < 0)
                continue;

            foreach (var (name, value) in WorkbenchCatalogSource.Constants(rest[..colon], rest[(colon + 1)..]))
            {
                constants.TryAdd(name, value);
            }
        }

        return constants;
    }

    /// <summary>
    /// The id of each object, a blob or a tree, or null where the commit has nothing at that path, in the order asked; null
    /// when git fails.
    /// </summary>
    private async Task<IReadOnlyList<string?>?> ObjectsAsync(string root, IReadOnlyList<string> names, CancellationToken cancellationToken)
    {
        if (await GitAsync(root, ["cat-file", "--batch-check=%(objectname) %(objecttype)"], cancellationToken, input: string.Concat(names.Select(n => n + "\n"))) is not { } answer)
            return null;

        var lines = answer.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.TrimEnd('\r')).ToList();

        return [.. names.Select((_, i) => i < lines.Count && lines[i].Split(' ') is [var id, "blob" or "tree"] ? id : null)];
    }

    /// <summary>A file's text, "" where the commit has no such file, or null when git fails to give it.</summary>
    private async Task<string?> BlobAsync(string root, string? id, CancellationToken cancellationToken)
    {
        if (id is null)
            return "";

        if (blobs.TryGetValue(id, out var text))
            return text;

        var content = new StringBuilder();
        var result = await cli.Runner.RunAsync(Git(root, ["cat-file", "blob", id]) with { OnOutputLine = line => content.Append(line).Append('\n') }, cancellationToken);

        if (result.Succeeded is false)
            return null;

        return blobs[id] = content.ToString();
    }

    /// <summary>Where the project's bit.json is in the repository, as "" at its root or "apps/shop/" below it.</summary>
    private string Prefix(string root)
    {
        var relative = Path.GetRelativePath(root, project.Directory).Replace('\\', '/');
        return relative is "." || relative.StartsWith("..", StringComparison.Ordinal) ? "" : relative.TrimEnd('/') + "/";
    }

    /// <summary>
    /// Starts a fetch of every remote when none ran for <see cref="FetchEvery"/>, from this window or any other, or the user's
    /// own, in any worktree: git writes the FETCH_HEAD of the worktree it fetches in. It never asks for a password; one that
    /// needs it fails and is tried again later.
    /// </summary>
    private void FetchWhenDue(string root)
    {
        if (fetching is { IsCompleted: false } || DateTimeOffset.UtcNow - fetchedAt < FetchEvery)
            return;

        try
        {
            if (project.GitCommonDirectory is { } common)
            {
                var worktrees = Path.Combine(common, "worktrees");
                IEnumerable<string> gitDirs = Directory.Exists(worktrees) ? Directory.EnumerateDirectories(worktrees).Prepend(common) : [common];

                if (gitDirs.Select(gitDir => Path.Combine(gitDir, "FETCH_HEAD")).Any(fetchHead => File.Exists(fetchHead) && DateTime.UtcNow - File.GetLastWriteTimeUtc(fetchHead) < FetchEvery))
                    return;
            }
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
        }

        fetchedAt = DateTimeOffset.UtcNow;
        fetching = Task.Run(async () =>
        {
            var result = await cli.Runner.RunAsync(Git(root, ["fetch", "--all", "--prune", "--quiet"]) with { Timeout = fetchTimeout, Quiet = false }, CancellationToken.None);

            if (result.Succeeded is false)
            {
                cli.Log.Write($"Couldn't fetch the project's branches: {result.Output.Trim()}");
            }
        });
    }

    private async Task<string?> GitAsync(string root, string[] arguments, CancellationToken cancellationToken, string? input = null, bool nothingFoundIsFine = false)
    {
        var result = await cli.Runner.RunAsync(Git(root, arguments) with { StandardInput = input }, cancellationToken);

        if (result.Succeeded || (nothingFoundIsFine && result.ExitCode == 1 && result.TimedOut is false))
            return result.Output;

        // Once, not on every refresh of the list, as when git isn't installed.
        var failure = $"git {arguments[0]} failed in {root}: {result.Output.Trim()}";

        if (failure != lastFailure)
        {
            cli.Log.Write(failure);
            lastFailure = failure;
        }

        return null;
    }

    /// <summary>
    /// git as the list reads the branches with it: every few seconds, and whole files at a time, so out of bit's log, but for
    /// the fetch. It never prompts, in a terminal or in a window: Git Credential Manager's, or the askpass program a desktop's
    /// SSH_ASKPASS names, which git and ssh open even with terminal prompts off.
    /// </summary>
    private static ProcessSpec Git(string root, string[] arguments) => new()
    {
        FileName = "git",
        Arguments = arguments,
        WorkingDirectory = root,
        Timeout = gitTimeout,
        Quiet = true,
        Environment = new Dictionary<string, string?>
        {
            ["GIT_TERMINAL_PROMPT"] = "0",
            ["GCM_INTERACTIVE"] = "never",
            ["GIT_ASKPASS"] = "",
            ["SSH_ASKPASS_REQUIRE"] = "never",
            ["GIT_PAGER"] = "cat",
            ["LC_ALL"] = "C"
        }
    };
}
