using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

/// <summary>Something a commit adds that a hook stops: in a commit when <see cref="Commit"/> is set, else in what is staged.</summary>
public sealed record HookFinding(string? Commit, string Path, int? Line, string Reason);

/// <summary>
/// The checks of the git hooks in a project's .githooks, which bit new and bit setup point git at, and which call bit hook:
/// pre-commit stops secrets and files that must not be committed, and pre-push stops them in any commit it pushes, and,
/// when the remote is public, a line marked private. Each returns <see cref="CliApp.ExitCheckFailed"/> to stop git.
/// </summary>
public sealed class GitHooks(CliServices cli)
{
    public const string Folder = ".githooks";

    public static readonly IReadOnlyList<string> Shims = ["pre-commit", "pre-push"];

    public static readonly TimeSpan PublicLifetime = TimeSpan.FromDays(1);

    public static readonly TimeSpan NotPublicLifetime = TimeSpan.FromMinutes(15);

    private static readonly string[] diffOptions = ["--raw", "-p", "-U0", "--no-color", "--no-ext-diff", "--no-textconv", "--no-renames", "--src-prefix=a/", "--dst-prefix=b/", "--diff-filter=ACMRT", "--no-abbrev"];

    private const string SecretsAdvice = "Keep keys in dotnet user-secrets or a GitHub secret, and large files out of git. If one is a false alarm, add its path to the allowlist of .gitleaks.toml, or end its line with a gitleaks:allow comment.";

    private string RemotesCache => Path.Combine(cli.Environment.BitDirectory, "git-remotes.json");

    public async Task<int> PreCommitAsync(CancellationToken cancellationToken)
    {
        if (await RootAsync(cancellationToken) is not { } root)
            return CliApp.ExitOk;

        var scan = new HookScan(HookRules.Allowlist(root));
        var diff = await GitAsync(root, ["diff", "--cached", .. diffOptions], scan.Read, cancellationToken);

        if (diff.Succeeded is false)
        {
            Say($"bit didn't check this commit for secrets: git diff failed ({GitError(diff)}).");
            return CliApp.ExitOk;
        }

        var findings = scan.Secrets.Concat(await TooLargeAsync(root, scan.Blobs, cancellationToken)).ToList();

        if (findings.Count == 0)
            return CliApp.ExitOk;

        Say("bit stopped this commit: it adds what must not be committed.");
        List(findings);
        Say($"Take them out of it (git restore --staged <file>). {SecretsAdvice}");
        return CliApp.ExitCheckFailed;
    }

    /// <param name="refs">What git gives a pre-push hook on its standard input: a line for each ref it pushes.</param>
    public async Task<int> PrePushAsync(string remote, string url, string refs, CancellationToken cancellationToken)
    {
        var updates = refs.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Where(parts => parts.Length == 4)
            .Select(parts => (Local: parts[1], RemoteRef: parts[2], Remote: parts[3]))
            .ToList();

        var tips = updates.Select(update => update.Local).Where(sha => IsZero(sha) is false).Distinct().ToList();

        if (tips.Count == 0 || await RootAsync(cancellationToken) is not { } root)
            return CliApp.ExitOk;

        var place = Describe(url);
        var isPublic = IsPublicAsync(root, remote, url, cancellationToken);
        var pushedBefore = await ExistingAsync(root, updates.Select(update => update.Remote).Where(sha => IsZero(sha) is false).Distinct(), cancellationToken);
        var (tracking, listed) = await RemoteHasAsync(root, remote, url, updates, cancellationToken);

        var scan = new HookScan(HookRules.Allowlist(root));
        var log = await GitAsync(root, ["log", "--format=%x01%H", "--cc", "--root", "--no-show-signature", .. diffOptions, .. tips, .. (tracking is null ? Array.Empty<string>() : ["--not", $"--remotes={tracking}"]), "--stdin", "--"], scan.Read, cancellationToken, string.Concat(pushedBefore.Concat(listed).Select(sha => $"^{sha}\n")));
        var visibility = await isPublic;
        var guardsPrivate = visibility is not false;

        if (log.Succeeded is false)
        {
            if (guardsPrivate)
            {
                Say($"bit stopped this push: {place} may be public, and bit couldn't read the commits it pushes to look for private content ({GitError(log)}).");
                return CliApp.ExitCheckFailed;
            }

            Say($"bit didn't check this push for secrets: git log failed ({GitError(log)}).");
            return CliApp.ExitOk;
        }

        var secrets = scan.Secrets.Concat(await TooLargeAsync(root, scan.Blobs, cancellationToken)).ToList();
        var marked = guardsPrivate ? scan.Private : [];

        if (secrets.Count == 0 && marked.Count == 0)
            return CliApp.ExitOk;

        Say($"bit stopped this push to {place}.");

        if (secrets.Count > 0)
        {
            Say("Its commits add what must not be committed:");
            List(secrets);
        }

        if (marked.Count > 0)
        {
            Say(visibility is true
                ? $"{place} is public, and its commits add lines marked bit:private:"
                : $"{place} may be public, as bit can't tell (git config remote.{(remote != url ? remote : "<name>")}.public false says it isn't), and its commits add lines marked bit:private:");
            List(marked);
        }

        Say("Write those commits again without them, such as with git reset --soft to the last commit the remote has and a new commit, then push again: once pushed, a commit stays readable through its pull request even after a force push.");

        if (secrets.Count > 0)
        {
            Say(SecretsAdvice);
        }

        return CliApp.ExitCheckFailed;
    }

    /// <summary>
    /// Whether anyone can read the remote, so private content must not reach it: git config remote.&lt;name&gt;.public says so
    /// when set, else github.com or gitlab.com, asked without a sign-in, with the answer kept for a while. Null for any other
    /// host and for no answer, which the private guard takes as public.
    /// </summary>
    public async Task<bool?> IsPublicAsync(string root, string remote, string url, CancellationToken cancellationToken)
    {
        if (remote != url)
        {
            var configured = await GitAsync(root, ["config", "--type=bool", "--get", $"remote.{remote}.public"], null, cancellationToken);

            if (configured.Succeeded && bool.TryParse(configured.Output.Trim(), out var value))
                return value;
        }

        if (RepositoryAddress.HostAndPath(url) is not var (host, path))
            return null;

        var key = $"{host.ToLowerInvariant()}/{(host.Equals("github.com", StringComparison.OrdinalIgnoreCase) ? path.ToLowerInvariant() : path)}";

        if (ReadCache(key) is { } cached)
            return cached;

        var answer = await AskHostAsync(host, path, cancellationToken);

        if (answer is { } known)
        {
            WriteCache(key, known);
        }

        return answer;
    }

    private async Task<bool?> AskHostAsync(string host, string path, CancellationToken cancellationToken)
    {
        var (address, isPublic) = host.ToLowerInvariant() switch
        {
            "github.com" => ($"https://api.github.com/repos/{path}", (Func<JsonNode, bool>)(json => json["private"]?.GetValue<bool>() is false)),
            "gitlab.com" => ($"https://gitlab.com/api/v4/projects/{Uri.EscapeDataString(path)}", json => json["visibility"]?.GetValue<string>() is "public"),
            _ => (null, null!)
        };

        if (address is null)
            return null;

        using var ownHandler = cli.Http is null ? new HttpClientHandler() : null;
        using var http = new HttpClient(cli.Http ?? ownHandler!, disposeHandler: false) { Timeout = TimeSpan.FromSeconds(5) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"bit-cli/{BuildInfo.Version.Split('+')[0]}");

        try
        {
            using var response = await http.GetAsync(address, cancellationToken);

            if (response.StatusCode is System.Net.HttpStatusCode.NotFound)
                return false;

            if (response.IsSuccessStatusCode is false)
                return null;

            return JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken)) is { } json && isPublic(json);
        }
        catch (Exception exp) when (exp is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private bool? ReadCache(string key)
    {
        try
        {
            if (File.Exists(RemotesCache) is false || JsonNode.Parse(File.ReadAllText(RemotesCache))?[key] is not JsonObject entry)
                return null;

            var isPublic = entry["public"]?.GetValue<bool>() is true;
            var checkedAt = entry["checked"]?.GetValue<DateTimeOffset>();
            var age = DateTimeOffset.UtcNow - checkedAt;

            return age is { } known && known >= TimeSpan.Zero && known < (isPublic ? PublicLifetime : NotPublicLifetime) ? isPublic : null;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    private void WriteCache(string key, bool isPublic)
    {
        try
        {
            var cache = File.Exists(RemotesCache) ? JsonNode.Parse(File.ReadAllText(RemotesCache)) as JsonObject ?? [] : [];
            cache[key] = new JsonObject { ["public"] = isPublic, ["checked"] = DateTimeOffset.UtcNow };
            AtomicFile.WriteAllText(RemotesCache, cache.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }));
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or JsonException)
        {
        }
    }

    /// <summary>
    /// Points the repository's git at its .githooks, in the repository's own config and relative to its working tree, so
    /// every worktree runs its own branch's hooks. It leaves hooks the repository already runs alone.
    /// </summary>
    public static async Task<StepResult> SetUpAsync(CliServices cli, string directory, CancellationToken cancellationToken)
    {
        const string skipped = "Skipped the git hooks";

        if (cli.Runner.FindExecutable("git") is null)
            return StepResult.Skipped(skipped, "git isn't installed");

        var top = await Git(directory, ["rev-parse", "--show-toplevel"]);

        if (top.Succeeded is false || top.Output.Trim() is not { Length: > 0 } topLevel)
            return StepResult.Skipped(skipped, "the project isn't in a git repository");

        var root = Path.GetFullPath(topLevel);
        var shims = Shims.Where(shim => File.Exists(Path.Combine(root, Folder, shim))).ToList();

        if (shims.Count == 0)
            return StepResult.Skipped(skipped, $"{root} has no {Folder} folder");

        var followUp = ProcessSpec.CommandsIn(root, cli.Environment.Os, $"git config core.hooksPath {Folder}");
        var current = (await Git(root, ["config", "--get", "core.hooksPath"])).Output.Trim();
        var isSet = current.TrimEnd('/', '\\') is Folder or "./" + Folder;

        if (current.Length > 0 && isSet is false)
            return StepResult.Warning("Left the git hooks as they are", $"core.hooksPath is {current}", followUp);

        if (isSet is false)
        {
            var hooksPath = await Git(root, ["rev-parse", "--git-path", "hooks"]);
            var hooks = hooksPath.Succeeded && hooksPath.Output.Trim() is { Length: > 0 } relative ? Path.GetFullPath(relative, root) : null;
            var own = hooks is not null && Directory.Exists(hooks)
                ? Directory.EnumerateFiles(hooks).Select(Path.GetFileName).OfType<string>().Where(name => name.StartsWith('.') is false && name.EndsWith(".sample", StringComparison.Ordinal) is false).Order(StringComparer.Ordinal).ToList()
                : [];

            if (own.Count > 0)
                return StepResult.Warning("Left the git hooks as they are", $"{Path.GetRelativePath(root, hooks!)} has hooks of its own: {string.Join(", ", own)}", followUp);
        }

        var detail = $"{string.Join(" and ", shims)}, from {Folder}{(MakeExecutable(root) ? "; made executable, which git add --chmod=+x records" : "")}";

        if (isSet)
            return StepResult.Succeeded("The git hooks are set up", detail);

        var set = await Git(root, ["config", "core.hooksPath", Folder]);

        return set.Succeeded
            ? StepResult.Succeeded("Set up the git hooks", detail)
            : StepResult.FromProcess(set, "", "Couldn't set up the git hooks", followUp);

        Task<ProcessResult> Git(string workingDirectory, string[] arguments) => cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = workingDirectory, Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);
    }

    /// <summary>
    /// Gives the shims in the folder's .githooks their executable bit, which git needs to run them on macOS and Linux and
    /// dotnet new doesn't keep. True when one lacked it.
    /// </summary>
    public static bool MakeExecutable(string root)
    {
        if (OperatingSystem.IsWindows())
            return false;

        var made = false;
        const UnixFileMode executable = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

        foreach (var shim in Shims.Select(shim => Path.Combine(root, Folder, shim)).Where(File.Exists))
        {
            var mode = File.GetUnixFileMode(shim);

            if ((mode & UnixFileMode.UserExecute) is 0)
            {
                File.SetUnixFileMode(shim, mode | executable);
                made = true;
            }
        }

        return made;
    }

    /// <summary>The files a commit adds that are over the size limit, by their blobs' sizes.</summary>
    private async Task<IReadOnlyList<HookFinding>> TooLargeAsync(string root, IReadOnlyList<(string? Commit, string Path, string Blob)> blobs, CancellationToken cancellationToken)
    {
        if (blobs.Count == 0)
            return [];

        var sizes = new Dictionary<string, long>(StringComparer.Ordinal);
        var result = await GitAsync(root, ["cat-file", "--batch-check=%(objectname) %(objectsize)"], line =>
        {
            if (line.Split(' ') is [var blob, var size] && long.TryParse(size, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var bytes))
            {
                sizes[blob] = bytes;
            }
        }, cancellationToken, string.Join('\n', blobs.Select(b => b.Blob).Distinct()) + "\n");

        return [.. blobs.Where(b => sizes.TryGetValue(b.Blob, out var size) && size > HookRules.MaxFileSize).Select(b => new HookFinding(b.Commit, b.Path, null, HookRules.TooLarge(sizes[b.Blob])))];
    }

    /// <summary>The remote's commits the repository has, of those it gave: the others can't be left out of git log.</summary>
    private async Task<IReadOnlyList<string>> ExistingAsync(string root, IEnumerable<string> commits, CancellationToken cancellationToken)
    {
        var list = commits.ToList();

        if (list.Count == 0)
            return [];

        var present = new List<string>();
        await GitAsync(root, ["cat-file", "--batch-check=%(objectname)"], line =>
        {
            if (line.Length > 0 && line.EndsWith(" missing", StringComparison.Ordinal) is false && line.Contains(' ', StringComparison.Ordinal) is false)
            {
                present.Add(line);
            }
        }, cancellationToken, string.Join('\n', list) + "\n");

        return present;
    }

    /// <summary>
    /// What the remote has already, which git log leaves out: its tracking refs when they describe where git pushes, else
    /// the branches it lists that the repository has. They describe another repository when the remote fetches from one
    /// address and pushes to another, or when its address changed since they were fetched, which shows in a branch the
    /// push names whose tracking ref isn't where the remote has it.
    /// </summary>
    private async Task<(string? Tracking, IReadOnlyList<string> Listed)> RemoteHasAsync(string root, string remote, string url, IReadOnlyList<(string Local, string RemoteRef, string Remote)> updates, CancellationToken cancellationToken)
    {
        var name = remote != url ? remote : await RemoteNamedAsync(root, url, cancellationToken);

        if (name is null || await GitAsync(root, ["remote", "get-url", name], null, cancellationToken) is not { Succeeded: true } fetchUrl)
            return (null, []);

        var tracked = new Dictionary<string, string>(StringComparer.Ordinal);
        await GitAsync(root, ["for-each-ref", "--format=%(objectname) %(refname)", $"refs/remotes/{name}"], line =>
        {
            if (line.Split(' ', 2) is [var sha, var trackingRef])
            {
                tracked[trackingRef] = sha;
            }
        }, cancellationToken);

        var agrees = IsSameRepository(fetchUrl.Output.Trim(), url) && updates
            .Where(update => update.RemoteRef.StartsWith("refs/heads/", StringComparison.Ordinal))
            .All(update => tracked.TryGetValue($"refs/remotes/{name}/{update.RemoteRef["refs/heads/".Length..]}", out var sha) ? sha == update.Remote : IsZero(update.Remote));

        if (agrees)
            return (name, []);

        var listed = new List<string>();
        var branches = await GitAsync(root, ["ls-remote", "--heads", url], line =>
        {
            if (line.Split('\t') is [var sha, _])
            {
                listed.Add(sha);
            }
        }, cancellationToken, timeout: TimeSpan.FromSeconds(30));

        return (null, branches.Succeeded ? await ExistingAsync(root, listed, cancellationToken) : []);
    }

    /// <summary>The name of a configured remote at the address git pushes to.</summary>
    private async Task<string?> RemoteNamedAsync(string root, string url, CancellationToken cancellationToken)
    {
        var remotes = await GitAsync(root, ["config", "--get-regexp", @"^remote\..*\.url$"], null, cancellationToken);

        return remotes.OutputLines
            .Select(line => line.Split(' ', 2))
            .Where(parts => parts.Length == 2 && parts[1].Trim() == url && parts[0].StartsWith("remote.", StringComparison.Ordinal) && parts[0].EndsWith(".url", StringComparison.Ordinal))
            .Select(parts => parts[0]["remote.".Length..^".url".Length])
            .FirstOrDefault();
    }

    private async Task<string?> RootAsync(CancellationToken cancellationToken)
    {
        var top = await GitAsync(cli.Environment.CurrentDirectory, ["rev-parse", "--show-toplevel"], null, cancellationToken);
        return top.Succeeded && top.Output.Trim() is { Length: > 0 } root ? Path.GetFullPath(root) : null;
    }

    private Task<ProcessResult> GitAsync(string root, IReadOnlyList<string> arguments, Action<string>? onLine, CancellationToken cancellationToken, string? input = null, TimeSpan? timeout = null)
    {
        return cli.Runner.RunAsync(new ProcessSpec
        {
            FileName = "git",
            Arguments = ["-c", "core.quotePath=false", .. arguments],
            WorkingDirectory = root,
            OnOutputLine = onLine,
            // git's warnings on standard error would otherwise come between the lines of a patch
            OnErrorLine = onLine is null ? null : _ => { },
            StandardInput = input,
            Timeout = timeout,
            Environment = new Dictionary<string, string?> { ["GIT_PAGER"] = "cat", ["LC_ALL"] = "C", ["GIT_TERMINAL_PROMPT"] = "0" }
        }, cancellationToken);
    }

    /// <summary>The remote as host/owner/name, without the user name or token its address may carry.</summary>
    private static string Describe(string url) => RepositoryAddress.HostAndPath(url) is var (host, path) ? $"{host}/{path}" : url.Contains('@', StringComparison.Ordinal) ? "the remote" : url;

    private static bool IsZero(string sha) => sha.Length > 0 && sha.All(c => c is '0');

    private static bool IsSameRepository(string address, string other) => RepositoryAddress.HostAndPath(address) is var (host, path) && RepositoryAddress.HostAndPath(other) is var (otherHost, otherPath)
        ? string.Equals($"{host}/{path}", $"{otherHost}/{otherPath}", StringComparison.OrdinalIgnoreCase)
        : address == other;

    private static string GitError(ProcessResult result) => result.OutputLines.LastOrDefault(line => line.StartsWith("fatal:", StringComparison.Ordinal) || line.StartsWith("error:", StringComparison.Ordinal))
        ?? $"exit code {result.ExitCode}";

    private void List(IEnumerable<HookFinding> findings)
    {
        var lines = findings
            .Select(f => $"  {(f.Commit is null ? "" : f.Commit[..Math.Min(8, f.Commit.Length)] + " ")}{f.Path}{(f.Line is { } line ? $":{line}" : "")}  {f.Reason}")
            .Distinct()
            .ToList();

        foreach (var line in lines.Take(20))
        {
            Say(line);
        }

        if (lines.Count > 20)
        {
            Say($"  and {lines.Count - 20} more");
        }
    }

    private void Say(string line) => cli.Console.Error.Profile.Out.Writer.WriteLine(line);
}

/// <summary>
/// Reads the output of git diff --raw -p or git log --raw -p (a line \x01 and the commit before each commit's), line by
/// line as git writes it: the files each commit adds or changes, by their raw lines, and the lines it adds, by its patch.
/// A merge's combined patch (--cc) counts only the lines it adds to every parent.
/// </summary>
internal sealed class HookScan(IReadOnlyList<Regex> allowlist)
{
    private string? commit;
    private string? path;
    private bool allowed;
    private bool inHunk;
    private int parents = 1;
    private int line;
    private int? keyHeader;

    public List<HookFinding> Secrets { get; } = [];

    public List<HookFinding> Private { get; } = [];

    public List<(string? Commit, string Path, string Blob)> Blobs { get; } = [];

    public void Read(string text)
    {
        if (inHunk && text.Length > 0 && text[0] is '+' or '-' or ' ')
        {
            ReadContent(text);
            return;
        }

        if (text.StartsWith('\\'))
            return;

        if (text.StartsWith("@@", StringComparison.Ordinal))
        {
            StartHunk(text);
            return;
        }

        inHunk = false;

        if (text.StartsWith('\x01'))
        {
            commit = text[1..].Trim();
            path = null;
            keyHeader = null;
        }
        else if (text.StartsWith(':'))
        {
            ReadRaw(text);
        }
        else if (text.StartsWith("diff ", StringComparison.Ordinal))
        {
            path = null;
            keyHeader = null;
        }
        else if (text.StartsWith("+++ ", StringComparison.Ordinal))
        {
            path = PatchPath(text[4..]);
            allowed = path is not null && HookRules.IsAllowed(allowlist, path);
        }
    }

    private void StartHunk(string text)
    {
        inHunk = true;
        keyHeader = null;
        parents = Math.Max(1, text.TakeWhile(c => c is '@').Count() - 1);
        var range = text.Split(' ').Skip(1).FirstOrDefault(part => part.StartsWith('+'));
        line = range is not null && int.TryParse(range[1..].Split(',')[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var start) ? start : 0;
    }

    private void ReadContent(string text)
    {
        var prefix = text.AsSpan(0, Math.Min(parents, text.Length));

        // A line only a parent has isn't in the result
        if (prefix.Contains('-'))
            return;

        var number = line++;

        if (path is null || prefix.ContainsAnyExcept('+'))
            return;

        Check(text.Length > parents ? text[parents..] : "", number);
    }

    private void Check(string content, int number)
    {
        if (HookRules.IsPrivateMarker(content))
        {
            Private.Add(new HookFinding(commit, path!, number, "marked bit:private"));
        }

        if (allowed)
            return;

        if (keyHeader is { } header)
        {
            if (HookRules.IsPrivateKeyMetadata(content))
                return;

            keyHeader = null;

            if (HookRules.IsPrivateKeyBody(content) && content.Contains("gitleaks:allow", StringComparison.Ordinal) is false)
            {
                Secrets.Add(new HookFinding(commit, path!, header, "a private key"));
                return;
            }
        }

        if (HookRules.Secret(content) is { } kind)
        {
            Secrets.Add(new HookFinding(commit, path!, number, kind));
        }
        else if (HookRules.IsPrivateKeyHeader(content) && content.Contains("gitleaks:allow", StringComparison.Ordinal) is false)
        {
            keyHeader = number;
        }
    }

    private void ReadRaw(string text)
    {
        var tab = text.IndexOf('\t');

        if (tab < 0)
            return;

        var colons = text.TakeWhile(c => c is ':').Count();
        var meta = text[colons..tab].Split(' ', StringSplitOptions.RemoveEmptyEntries);

        // The modes of every parent and the result, their blobs, then the status
        if (meta.Length < 2 * (colons + 1) + 1)
            return;

        var mode = meta[colons];
        var blob = meta[2 * colons + 1];

        if (mode is "000000" or "160000")
            return;

        var file = Unquote(text[(tab + 1)..]);

        if (HookRules.IsAllowed(allowlist, file) is false && HookRules.ForbiddenPath(file) is { } reason)
        {
            Secrets.Add(new HookFinding(commit, file, null, reason));
        }

        Blobs.Add((commit, file, blob));
    }

    private static string? PatchPath(string text)
    {
        var value = text.TrimEnd('\r', '\t');

        if (value is "/dev/null")
            return null;

        value = Unquote(value);
        return value.StartsWith("b/", StringComparison.Ordinal) ? value[2..] : value;
    }

    /// <summary>A path as git writes it, in double quotes with C escapes when it holds a quote, a backslash or a control character.</summary>
    private static string Unquote(string value)
    {
        if (value.Length < 2 || value[0] is not '"' || value[^1] is not '"')
            return value;

        var bytes = new List<byte>();

        for (var i = 1; i < value.Length - 1; i++)
        {
            var c = value[i];

            if (c is not '\\' || i + 1 >= value.Length - 1)
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(c.ToString()));
                continue;
            }

            var next = value[++i];

            if (next is >= '0' and <= '7' && i + 2 < value.Length - 1)
            {
                bytes.Add(Convert.ToByte(value.Substring(i, 3), 8));
                i += 2;
                continue;
            }

            bytes.Add((byte)(next switch { 'a' => '\a', 'b' => '\b', 't' => '\t', 'n' => '\n', 'v' => '\v', 'f' => '\f', 'r' => '\r', _ => next }));
        }

        return Encoding.UTF8.GetString([.. bytes]);
    }
}
