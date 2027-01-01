using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

/// <summary>Something a commit adds that a hook stops: in a commit when <see cref="Commit"/> is set, else in what is staged.</summary>
public sealed record HookFinding(string? Commit, string Path, int? Line, string Reason);

/// <summary>
/// The two git hooks bit new, bit setup and bit copy write into the repository's own hooks folder, and the checks they call
/// with bit hook: pre-commit stops secrets and files that must not be committed, and pre-push stops them in any commit it pushes, and,
/// when the remote is public, a line marked private. Each returns <see cref="CliApp.ExitCheckFailed"/> to stop git.
/// </summary>
public sealed class GitHooks(CliServices cli)
{
    // What tells a hook bit wrote from one of the repository's own
    private const string Signature = "# bit setup writes this file";

    private static readonly (string Hook, string Script)[] scripts =
    [
        ("pre-commit", Script("pre-commit", "commit", "secrets")),
        ("pre-push", Script("pre-push", "push", "secrets or private content"))
    ];

    private static readonly string[] diffOptions = ["--raw", "-p", "-U1", "--no-color", "--no-ext-diff", "--no-textconv", "--no-renames", "--src-prefix=a/", "--dst-prefix=b/", "--diff-filter=ACMRT", "--no-abbrev"];

    private const string SecretsAdvice = "Keep keys in dotnet user-secrets or a GitHub secret. If one is a false alarm, add its path to the allowlist of .gitleaks.toml";

    private const string LargeFilesAdvice = "A file over 10 MB stays out of git: add it to .gitignore.";

    private string? allowlistError;

    public async Task<int> PreCommitAsync(CancellationToken cancellationToken)
    {
        if (await RootAsync(cancellationToken) is not { } root)
            return CliApp.ExitOk;

        var scan = new HookScan(Allowlist(root));
        var diff = await GitAsync(root, ["diff", "--cached", .. diffOptions], scan.Read, cancellationToken);

        if (diff.Succeeded is false)
        {
            Say($"bit didn't check this commit for secrets: git diff failed ({GitError(diff)}).");
            return CliApp.ExitOk;
        }

        var large = await TooLargeAsync(root, scan.Blobs, cancellationToken);

        if (scan.Secrets.Count == 0 && large.Count == 0)
            return CliApp.ExitOk;

        Say("bit stopped this commit: it adds what must not be committed.");
        List(scan.Secrets.Concat(large));
        Say($"{(scan.Secrets.Count > 0 ? "Take the key out of its file and git add it again, or leave" : "Leave")} the file out with git reset <file>.");
        SayAdvice(scan.Secrets, large, ", or end its line with a gitleaks:allow comment.");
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
        var pushedBefore = await ExistingAsync(root, updates.Select(update => update.Remote).Where(sha => IsZero(sha) is false).Distinct(), cancellationToken);
        var (tracking, listed) = await RemoteHasAsync(root, remote, url, updates, cancellationToken);

        var scan = new HookScan(Allowlist(root));
        var log = await GitAsync(root, ["log", "--format=%x01%H", "--cc", "--root", "--no-show-signature", .. diffOptions, "--stdin", .. (tracking is null ? Array.Empty<string>() : ["--not", $"--remotes={tracking}"]), "--"], scan.Read, cancellationToken, string.Concat(tips.Concat(pushedBefore.Concat(listed).Select(sha => $"^{sha}")).Select(line => $"{line}\n")));
        bool? visibility = log.Succeeded && scan.Private.Count == 0 ? false : await IsPublicAsync(root, remote, url, cancellationToken);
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

        var large = await TooLargeAsync(root, scan.Blobs, cancellationToken);
        var secrets = scan.Secrets.Concat(large).ToList();
        var marked = guardsPrivate ? scan.Private : [];

        if (secrets.Count == 0 && marked.Count == 0)
            return CliApp.ExitOk;

        var write = "Write";

        Say($"bit stopped this push to {place}.");

        if (secrets.Count > 0)
        {
            Say("Its commits add what must not be committed:");
            List(secrets);
        }

        if (marked.Count > 0)
        {
            Say($"{place} {(visibility is true ? "is public" : "may be public, as bit can't tell")}, and its commits add lines marked bit:private:");
            List(marked);

            if (visibility is null)
            {
                Say($"If it isn't public, run git config remote.{(remote != url ? remote : "<name>")}.public false and push again.");
                write = secrets.Count == 0 ? "If it is, write" : write;
            }
        }

        Say($"{write} those commits again without them, such as with git reset --soft to the last commit the remote has and a new commit, then push again: once pushed, a commit stays readable through its pull request even after a force push.");
        SayAdvice(scan.Secrets, large, ", which counts at once.");
        return CliApp.ExitCheckFailed;
    }

    /// <summary>
    /// Whether anyone can read the remote, so private content must not reach it: git config remote.&lt;name&gt;.public says so
    /// when set, else github.com or gitlab.com, asked without a sign-in. Null for any other host and for no answer, which the
    /// private guard takes as public.
    /// </summary>
    private async Task<bool?> IsPublicAsync(string root, string remote, string url, CancellationToken cancellationToken)
    {
        if (remote != url)
        {
            var configured = await GitAsync(root, ["config", "--type=bool", "--get", $"remote.{remote}.public"], null, cancellationToken);

            if (configured.Succeeded && bool.TryParse(configured.Output.Trim(), out var value))
                return value;
        }

        return RepositoryAddress.HostAndPath(url) is var (host, path) ? await AskHostAsync(host, path, cancellationToken) : null;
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

    /// <summary>
    /// Writes the two hooks into the folder git names, which every branch and worktree of the repository shares. It leaves
    /// hooks the repository already has alone.
    /// </summary>
    public static async Task<StepResult> SetUpAsync(CliServices cli, string directory, CancellationToken cancellationToken)
    {
        const string skipped = "Skipped the git hooks";
        const string left = "Left the git hooks as they are";

        if (cli.Runner.FindExecutable("git") is null)
            return StepResult.Skipped(skipped, "git isn't installed");

        var top = await Git(directory, ["rev-parse", "--show-toplevel"]);

        if (top.Succeeded is false || top.Output.Trim() is not { Length: > 0 } topLevel)
            return StepResult.Skipped(skipped, "the project isn't in a git repository");

        var root = Path.GetFullPath(topLevel);

        // bit's own setting, which would keep git from the folder the hooks are in
        if ((await Git(root, ["config", "--local", "--get", "core.hooksPath"])).Output.Trim() is ".githooks")
        {
            await Git(root, ["config", "--local", "--unset-all", "core.hooksPath"]);
        }

        if ((await Git(root, ["config", "--get", "core.hooksPath"])).Output.Trim() is { Length: > 0 } other)
            return StepResult.Warning(left, $"core.hooksPath is {other}", hint: "git runs the hooks of one folder only: without that setting, bit setup sets bit's up, and git stops running those.");

        var hooksPath = await Git(root, ["rev-parse", "--git-path", "hooks"]);

        if (hooksPath.Succeeded is false)
            return StepResult.FromProcess(hooksPath, "", "Couldn't set up the git hooks", followUp: null);

        var folder = Directory.CreateDirectory(Path.GetFullPath(hooksPath.Output.Trim(), root)).FullName;
        var own = new List<string>();

        foreach (var (hook, script) in scripts)
        {
            var file = Path.Combine(folder, hook);

            if (File.Exists(file) && (await File.ReadAllTextAsync(file, cancellationToken)).Contains(Signature, StringComparison.Ordinal) is false)
            {
                own.Add(hook);
                continue;
            }

            await File.WriteAllTextAsync(file, script, cancellationToken);

            if (OperatingSystem.IsWindows() is false)
            {
                File.SetUnixFileMode(file, File.GetUnixFileMode(file) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
            }
        }

        var place = Path.GetRelativePath(root, folder);

        return own.Count is 0
            ? StepResult.Succeeded("Set up the git hooks", $"{string.Join(" and ", scripts.Select(script => script.Hook))}, in {place}")
            : StepResult.Warning(left, $"{place} has its own {string.Join(" and ", own)}", hint: "Delete it and run bit setup again to have bit's instead, which turns yours off.");

        Task<ProcessResult> Git(string workingDirectory, string[] arguments) => cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = workingDirectory, Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);
    }

    /// <summary>A hook for sh, which runs bit once and stops git only when bit says so.</summary>
    private static string Script(string hook, string work, string sought) => $$"""
        #!/bin/sh
        {{Signature}} and keeps it up to date, so a change made here is lost (bit hook {{hook}} --help says what it stops).
        # A git app started outside a terminal may not have the folder of .NET's global tools on its PATH
        PATH="$PATH:$HOME/.dotnet/tools"
        command -v bit >/dev/null 2>&1 || { echo "bit isn't on the PATH, so this {{work}} wasn't checked for {{sought}}: dotnet tool install --global Bit.Cli brings it." >&2; exit 0; }
        out=$(bit hook {{hook}} "$@" 2>&1)
        code=$?
        case $code in
            0) [ -z "$out" ] || printf '%s\n' "$out" >&2 ;;
            3) printf '%s\n' "$out" >&2; exit 1 ;;
            *) echo "bit didn't check this {{work}} for {{sought}} (bit hook ended with $code); bit update brings a bit that can." >&2 ;;
        esac
        exit 0

        """.ReplaceLineEndings("\n");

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
    /// What the remote has already, which git log leaves out: its tracking refs when a branch the push names shows that they
    /// describe where git pushes, else the branches the remote lists. They describe another repository when the remote
    /// fetches from one address and pushes to another, or when its address changed since they were fetched.
    /// </summary>
    private async Task<(string? Tracking, IReadOnlyList<string> Listed)> RemoteHasAsync(string root, string remote, string url, IReadOnlyList<(string Local, string RemoteRef, string Remote)> updates, CancellationToken cancellationToken)
    {
        const string heads = "refs/heads/";

        var name = remote != url ? remote : await RemoteNamedAsync(root, url, cancellationToken);
        var fetches = name is not null && await GitAsync(root, ["remote", "get-url", name], null, cancellationToken) is { Succeeded: true } fetchUrl && IsSameRepository(fetchUrl.Output.Trim(), url);
        var tracked = new Dictionary<string, string>(StringComparer.Ordinal);

        if (fetches)
        {
            await GitAsync(root, ["for-each-ref", "--format=%(objectname) %(refname)", $"refs/remotes/{name}/"], line =>
            {
                if (line.Split(' ', 2) is [var sha, var trackingRef])
                {
                    tracked[trackingRef[$"refs/remotes/{name}/".Length..]] = sha;
                }
            }, cancellationToken);
        }

        var branches = updates.Where(update => update.RemoteRef.StartsWith(heads, StringComparison.Ordinal)).Select(update => (Name: update.RemoteRef[heads.Length..], update.Remote)).ToList();
        var agrees = fetches && branches.All(branch => tracked.TryGetValue(branch.Name, out var sha) ? sha == branch.Remote : IsZero(branch.Remote));

        if (agrees && branches.Any(branch => tracked.ContainsKey(branch.Name)))
            return (name, []);

        var listed = new Dictionary<string, string>(StringComparer.Ordinal);
        var answer = await GitAsync(root, ["ls-remote", "--heads", url], line =>
        {
            if (line.Split('\t') is [var sha, var branch] && branch.StartsWith(heads, StringComparison.Ordinal))
            {
                listed[branch[heads.Length..]] = sha;
            }
        }, cancellationToken, timeout: TimeSpan.FromSeconds(30));

        if (answer.Succeeded is false)
            return (agrees ? name : null, []);

        // With one branch where it was last fetched, what was fetched of a branch that moved on since counts too
        var fetched = listed.Any(branch => tracked.GetValueOrDefault(branch.Key) == branch.Value) ? tracked.Where(branch => listed.ContainsKey(branch.Key)).Select(branch => branch.Value) : [];

        return (null, await ExistingAsync(root, listed.Values.Concat(fetched).Distinct(), cancellationToken));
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

    private IReadOnlyList<Regex> Allowlist(string root) => HookRules.Allowlist(root, error => allowlistError = error);

    private void SayAdvice(IReadOnlyList<HookFinding> secrets, IReadOnlyList<HookFinding> large, string falseAlarm)
    {
        if (secrets.Count > 0)
        {
            Say(SecretsAdvice + falseAlarm);

            if (allowlistError is not null)
            {
                Say($".gitleaks.toml can't be read, so its allowlist doesn't count: {allowlistError}");
            }
        }

        if (large.Count > 0)
        {
            Say(LargeFilesAdvice);
        }
    }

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
    private bool added;
    private int parents = 1;
    private int line;
    private int? keyHeader;

    public List<HookFinding> Secrets { get; } = [];

    public List<HookFinding> Private { get; } = [];

    public List<(string? Commit, string Path, string Blob)> Blobs { get; } = [];

    public void Read(string text)
    {
        if (text.StartsWith("@@", StringComparison.Ordinal))
        {
            StartHunk(text);
            return;
        }

        if (inHunk && text.StartsWith("diff ", StringComparison.Ordinal) is false && text.StartsWith('\x01') is false)
        {
            ReadContent(text);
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
        added = false;
        keyHeader = null;
        parents = Math.Max(1, text.TakeWhile(c => c is '@').Count() - 1);
        var range = text.Split(' ').Skip(1).FirstOrDefault(part => part.StartsWith('+'));
        line = range is not null && int.TryParse(range[1..].Split(',')[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var start) ? start : 0;
    }

    private void ReadContent(string text)
    {
        if (text.StartsWith('\\'))
            return;

        // The rest of a line that has a carriage return in it, which ends a line as it's read here
        if (text.Length == 0 || text[0] is not ('+' or '-' or ' '))
        {
            if (added)
            {
                Check(text, line - 1);
            }

            return;
        }

        var prefix = text.AsSpan(0, Math.Min(parents, text.Length));
        added = false;

        // A line only a parent has isn't in the result
        if (prefix.Contains('-'))
            return;

        var number = line++;

        if (path is null)
            return;

        var content = text.Length > parents ? text[parents..] : "";

        if (prefix.ContainsAnyExcept('+'))
        {
            keyHeader = IsKeyHeader(content) ? number : null;
            return;
        }

        added = true;
        Check(content, number);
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
        else if (IsKeyHeader(content))
        {
            keyHeader = number;
        }
    }

    private static bool IsKeyHeader(string content) => HookRules.IsPrivateKeyHeader(content) && content.Contains("gitleaks:allow", StringComparison.Ordinal) is false;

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
