using System.Text.Json;
using Bit.Cli.Infrastructure;
using Microsoft.Extensions.FileSystemGlobbing;

namespace Bit.Cli.Projects;

/// <summary>A worktree of a repository, as git worktree list tells it. The first one is the repository's main working tree.</summary>
public sealed record Worktree(string Folder, string? Branch, string? Head, bool IsMain, bool IsLocked, bool FolderIsGone)
{
    public string Name => Path.GetFileName(Path.TrimEndingDirectorySeparator(Folder));
}

/// <summary>
/// The git work of bit worktree: one worktree per task, in a folder next to the repository's main working tree,
/// <c>&lt;main folder&gt;.Worktrees/&lt;short name&gt;</c>, on a branch of its own off an up-to-date main.
/// </summary>
public sealed class Worktrees(CliServices cli, string mainFolder)
{
    private static readonly TimeSpan GitTimeout = TimeSpan.FromMinutes(2);

    /// <summary>As long as bit setup gives a clone: a big repository's checkout, with Git LFS, takes minutes.</summary>
    private static readonly TimeSpan CheckoutTimeout = TimeSpan.FromMinutes(30);

    /// <summary>git's question for a sign-in is lost under the spinner, and waits for an answer until the time is over.</summary>
    private static readonly Dictionary<string, string?> noQuestions = new() { ["GIT_TERMINAL_PROMPT"] = "0" };

    /// <summary>The git-ignored files of the main working tree that a new worktree gets a copy of: local settings the app and the AI tools read.</summary>
    public static readonly string[] LocalFiles = [".env", ".env.*", "*.local.json", "google-services.json", "GoogleService-Info.plist"];

    private static readonly string[] skippedFolders = ["bin", "obj", "node_modules", ".vs", "artifacts", ".git"];

    public string MainFolder { get; } = mainFolder;

    /// <summary>Where a worktree of this repository goes by default: <c>&lt;main folder&gt;.Worktrees/&lt;the branch's last part&gt;</c>.</summary>
    public string DefaultFolder(string branch) => Path.Combine($"{Path.TrimEndingDirectorySeparator(MainFolder)}.Worktrees", branch.Split('/', StringSplitOptions.RemoveEmptyEntries)[^1]);

    /// <summary>The repository's main working tree, from any folder of it or of one of its worktrees; null outside a git repository.</summary>
    public static async Task<Worktrees?> FindAsync(CliServices cli, string folder, CancellationToken cancellationToken)
    {
        var list = await GitAsync(cli, folder, ["worktree", "list", "--porcelain"], cancellationToken);

        if (list.Succeeded is false)
            return null;

        return Parse(list.Output).FirstOrDefault() is { } main ? new Worktrees(cli, main.Folder) : null;
    }

    public async Task<IReadOnlyList<Worktree>> ListAsync(CancellationToken cancellationToken)
    {
        var list = await GitAsync(cli, MainFolder, ["worktree", "list", "--porcelain"], cancellationToken);
        return list.Succeeded ? Parse(list.Output) : [];
    }

    public static IReadOnlyList<Worktree> Parse(string porcelain)
    {
        var worktrees = new List<Worktree>();

        foreach (var block in porcelain.Replace("\r\n", "\n", StringComparison.Ordinal).Split("\n\n", StringSplitOptions.RemoveEmptyEntries))
        {
            var lines = block.Split('\n', StringSplitOptions.RemoveEmptyEntries);

            if (lines.FirstOrDefault(l => l.StartsWith("worktree ", StringComparison.Ordinal)) is not { } first)
                continue;

            var folder = Path.GetFullPath(first["worktree ".Length..].Trim());
            var branch = lines.FirstOrDefault(l => l.StartsWith("branch ", StringComparison.Ordinal))?["branch ".Length..].Trim();
            var head = lines.FirstOrDefault(l => l.StartsWith("HEAD ", StringComparison.Ordinal))?["HEAD ".Length..].Trim();

            worktrees.Add(new Worktree(
                folder,
                branch?.StartsWith("refs/heads/", StringComparison.Ordinal) is true ? branch["refs/heads/".Length..] : branch,
                head,
                IsMain: worktrees.Count == 0,
                IsLocked: lines.Any(l => l == "locked" || l.StartsWith("locked ", StringComparison.Ordinal)),
                FolderIsGone: Directory.Exists(folder) is false));
        }

        return worktrees;
    }

    /// <summary>
    /// The worktree a name means: its folder, the folder's name or its branch. Folders are compared as
    /// <see cref="ProjectKey.Normalize"/> writes them, links followed: git lists them at the path the links lead to, so
    /// on macOS a folder under <c>/var</c> is listed under <c>/private/var</c>. Case is ignored, as macOS's and Windows'
    /// volumes ignore it. A folder's name that two worktrees share means neither.
    /// </summary>
    public static Worktree? Find(IReadOnlyList<Worktree> worktrees, string name, string currentDirectory)
    {
        var path = ProjectKey.Normalize(Path.GetFullPath(name, currentDirectory));

        return worktrees.FirstOrDefault(w => string.Equals(ProjectKey.Normalize(w.Folder), path, StringComparison.OrdinalIgnoreCase))
            ?? worktrees.FirstOrDefault(w => string.Equals(w.Branch, name, StringComparison.Ordinal))
            ?? (worktrees.Where(w => string.Equals(w.Name, name, StringComparison.OrdinalIgnoreCase)).ToList() is [var only] ? only : null);
    }

    public async Task<bool> IsValidBranchNameAsync(string branch, CancellationToken cancellationToken) =>
        (await GitAsync(cli, MainFolder, ["check-ref-format", "--branch", branch], cancellationToken)).Succeeded;

    public async Task<bool> HasRemoteAsync(string remote, CancellationToken cancellationToken) =>
        (await GitAsync(cli, MainFolder, ["remote"], cancellationToken)).OutputLines.Any(r => r.Trim() == remote);

    public Task<ProcessResult> FetchAsync(CancellationToken cancellationToken) => GitAsync(cli, MainFolder, ["fetch", "origin", "--quiet"], cancellationToken, environment: noQuestions);

    public async Task<bool> RefExistsAsync(string reference, CancellationToken cancellationToken) =>
        (await GitAsync(cli, MainFolder, ["show-ref", "--verify", "--quiet", reference], cancellationToken)).Succeeded;

    /// <summary>What a new branch starts from: origin's default branch, else origin/main, else main, else the main working tree's HEAD.</summary>
    public async Task<string> DefaultBaseAsync(CancellationToken cancellationToken)
    {
        var originHead = await GitAsync(cli, MainFolder, ["symbolic-ref", "--quiet", "--short", "refs/remotes/origin/HEAD"], cancellationToken);

        if (originHead.Succeeded && originHead.Output.Trim() is { Length: > 0 } head)
            return head;

        if (await RefExistsAsync("refs/remotes/origin/main", cancellationToken))
            return "origin/main";

        return await RefExistsAsync("refs/heads/main", cancellationToken) ? "main" : "HEAD";
    }

    /// <summary>
    /// Creates the worktree: on the branch when it exists here, tracking origin's when only origin has it, or else a new branch
    /// off <paramref name="from"/> that tracks nothing, so its first push sets where it goes.
    /// </summary>
    public async Task<(ProcessResult Result, string How)> AddAsync(string folder, string branch, string from, CancellationToken cancellationToken)
    {
        if (await RefExistsAsync($"refs/heads/{branch}", cancellationToken))
            return (await GitAsync(cli, MainFolder, ["worktree", "add", folder, branch], cancellationToken, CheckoutTimeout), "on the existing branch");

        if (await RefExistsAsync($"refs/remotes/origin/{branch}", cancellationToken))
            return (await GitAsync(cli, MainFolder, ["worktree", "add", "--track", "-b", branch, folder, $"origin/{branch}"], cancellationToken, CheckoutTimeout), $"tracking origin/{branch}");

        return (await GitAsync(cli, MainFolder, ["worktree", "add", "--no-track", "-b", branch, folder, from], cancellationToken, CheckoutTimeout), $"off {from}");
    }

    /// <summary>
    /// Copies the main working tree's own git-ignored local files (<see cref="LocalFiles"/>) into the new worktree, not those
    /// of a repository or worktree inside it, leaving any it already has.
    /// </summary>
    public async Task<IReadOnlyList<string>> CopyLocalFilesAsync(string folder, CancellationToken cancellationToken)
    {
        var ignored = await GitAsync(cli, MainFolder, ["ls-files", "-z", "--others", "--ignored", "--exclude-standard", "--directory", "--no-empty-directory"], cancellationToken);

        if (ignored.Succeeded is false)
            return [];

        var matcher = new Matcher(StringComparison.OrdinalIgnoreCase);
        matcher.AddIncludePatterns(LocalFiles.Select(pattern => $"**/{pattern}"));

        var copied = new List<string>();

        // git names a folder whose files it all ignores, like .claude/ with only settings.local.json in it, as that folder alone
        var entries = ignored.Output.Split('\0').Select(l => l.Trim('\r', '\n')).Where(l => l.Length > 0).SelectMany(entry => entry.EndsWith('/')
            ? entry.TrimEnd('/').Split('/').Any(part => skippedFolders.Contains(part, StringComparer.OrdinalIgnoreCase)) || ProjectContext.IsWorkingTree(Path.Combine(MainFolder, entry))
                ? []
                : ProjectContext.FilesUnder(Path.Combine(MainFolder, entry), "*").Select(file => Path.GetRelativePath(MainFolder, file).Replace('\\', '/'))
            : [entry]);

        foreach (var relative in entries)
        {
            if (relative.Split('/').SkipLast(1).Any(part => skippedFolders.Contains(part, StringComparer.OrdinalIgnoreCase)) || matcher.Match(relative).HasMatches is false)
                continue;

            var source = Path.Combine(MainFolder, relative);
            var target = Path.Combine(folder, relative);

            if (File.Exists(source) is false || File.Exists(target))
                continue;

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(source, target);
                copied.Add(relative);
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                cli.Log.Write($"worktree: couldn't copy {relative}: {exp.Message}");
            }
        }

        return copied;
    }

    /// <summary>How many files a worktree has changed and how many commits of it no remote has; null when git can't tell.</summary>
    public async Task<(int? Changed, int? NotPushed)> StateAsync(Worktree worktree, CancellationToken cancellationToken)
    {
        if (worktree.FolderIsGone)
            return (null, null);

        var status = await GitAsync(cli, worktree.Folder, ["status", "--porcelain", "--untracked-files=normal"], cancellationToken);
        var upstream = await GitAsync(cli, worktree.Folder, ["rev-list", "--count", "@{u}..HEAD"], cancellationToken);
        var notPushed = upstream.Succeeded ? upstream : await GitAsync(cli, worktree.Folder, ["rev-list", "--count", "HEAD", "--not", "--remotes"], cancellationToken);

        return (status.Succeeded ? status.OutputLines.Count() : null, notPushed.Succeeded && int.TryParse(notPushed.Output.Trim(), out var count) ? count : null);
    }

    /// <summary>The newest pull request of a branch on GitHub, when the GitHub CLI is there and signed in: its number and state.</summary>
    public async Task<string?> PullRequestAsync(string branch, CancellationToken cancellationToken)
    {
        if (cli.Runner.FindExecutable("gh") is null)
            return null;

        var list = await cli.Runner.RunAsync(new ProcessSpec { FileName = "gh", Arguments = ["pr", "list", "--state", "all", "--head", branch, "--limit", "1", "--json", "number,state"], WorkingDirectory = MainFolder, Timeout = TimeSpan.FromSeconds(30) }, cancellationToken);

        if (list.Succeeded is false)
            return null;

        try
        {
            using var document = JsonDocument.Parse(list.Output);
            var pullRequest = document.RootElement.EnumerateArray().FirstOrDefault();

            return pullRequest.ValueKind is JsonValueKind.Object ? $"#{pullRequest.GetProperty("number").GetInt32()} {pullRequest.GetProperty("state").GetString()?.ToLowerInvariant()}" : null;
        }
        catch (Exception exp) when (exp is JsonException or InvalidOperationException or KeyNotFoundException)
        {
            return null;
        }
    }

    /// <summary>The branch the main working tree is on; null when it is detached or git can't tell.</summary>
    public async Task<string?> MainBranchAsync(CancellationToken cancellationToken)
    {
        var current = await GitAsync(cli, MainFolder, ["branch", "--show-current"], cancellationToken);
        return current.Succeeded && current.Output.Trim() is { Length: > 0 } branch ? branch : null;
    }

    /// <summary>How many commits git rev-list finds, such as in <c>HEAD..origin/main</c>; null when git can't tell.</summary>
    public async Task<int?> CountAsync(string[] commits, CancellationToken cancellationToken)
    {
        var count = await GitAsync(cli, MainFolder, ["rev-list", "--count", .. commits], cancellationToken);
        return count.Succeeded && int.TryParse(count.Output.Trim(), out var found) ? found : null;
    }

    /// <summary>
    /// Moves the main working tree's branch up to <paramref name="to"/> when it is only behind it, as git pull does. Never
    /// with merge.autoStash, which would stash a change the new commits overwrite and leave a conflict putting it back.
    /// </summary>
    public Task<ProcessResult> FastForwardMainAsync(string to, CancellationToken cancellationToken) => GitAsync(cli, MainFolder, ["merge", "--ff-only", "--no-autostash", "--quiet", to], cancellationToken);

    public Task<ProcessResult> DeleteBranchAsync(string branch, CancellationToken cancellationToken) => GitAsync(cli, MainFolder, ["branch", "-D", branch], cancellationToken);

    /// <summary>Takes a worktree whose folder is gone off the repository's worktrees, that one alone. git refuses a locked one, such as one on a drive that isn't connected.</summary>
    public Task<ProcessResult> ForgetAsync(Worktree worktree, CancellationToken cancellationToken) => GitAsync(cli, MainFolder, ["worktree", "remove", "--force", worktree.Folder], cancellationToken);

    private static Task<ProcessResult> GitAsync(CliServices cli, string folder, string[] arguments, CancellationToken cancellationToken, TimeSpan? timeout = null, Dictionary<string, string?>? environment = null) =>
        cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder, Environment = environment, Timeout = timeout ?? GitTimeout }, cancellationToken);
}
