using Bit.Cli.Licensing;

namespace Bit.Cli.Projects;

/// <summary>
/// The names one project goes by in the user's own settings (See <see cref="Infrastructure.ProjectSettings"/>), the same in
/// every clone and worktree of it: its bit Fabric project id, which its bit.json carries, and the git common directory
/// of its clone, which every worktree of the clone shares. A setting is looked up by the id first, then by the git
/// directory, so one written before the project had an id still applies.
/// </summary>
/// <param name="ProjectId"><c>project:</c> and the project id from bit.json, lower-case with hyphens; null without one.</param>
/// <param name="Git"><c>git:</c> and the absolute git common directory; null outside a git repository.</param>
/// <param name="Name">The project's name, to recognize the entry by in the file: bit.json's, or the clone's folder name.</param>
public sealed record ProjectKey(string? ProjectId, string? Git, string Name)
{
    public const string ProjectIdPrefix = "project:";

    public const string GitPrefix = "git:";

    /// <summary>The name a new setting is written under: the project id when there is one.</summary>
    public string Preferred => ProjectId ?? Git!;

    /// <summary>Every name of the project, in the order a setting is looked up.</summary>
    public IEnumerable<string> All => new[] { ProjectId, Git }.OfType<string>();

    /// <summary>The project <paramref name="folder"/> belongs to; null outside a bit project and outside a git repository.</summary>
    public static ProjectKey? Find(string folder)
    {
        string? projectId = null;
        string? name = null;

        if (BitJsonFile.Find(folder) is { } bitJson)
        {
            name = bitJson.Name;

            if (bitJson.ProjectId is { } id)
            {
                projectId = ProjectIdPrefix + id.ToString("D");
            }
        }

        string? git = null;

        if (GitCommonDirectory(folder) is { } commonDirectory)
        {
            git = GitPrefix + Normalize(commonDirectory);
            name ??= Path.GetFileName(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(commonDirectory))) is { Length: > 0 } clone ? clone : commonDirectory;
        }

        return projectId is null && git is null ? null : new ProjectKey(projectId, git, name!);
    }

    /// <summary>
    /// What <c>git rev-parse --path-format=absolute --git-common-dir</c> prints, read from the files without running git:
    /// the nearest <c>.git</c> at or above <paramref name="folder"/>. A folder is the common directory itself. A file, as in
    /// a worktree or a submodule, says <c>gitdir: &lt;path&gt;</c>, and that directory's <c>commondir</c> file, when it has
    /// one, names the common directory relative to it.
    /// </summary>
    public static string? GitCommonDirectory(string folder)
    {
        try
        {
            for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent)
            {
                var dotGit = Path.Combine(current.FullName, ".git");

                if (Directory.Exists(dotGit))
                    return Path.GetFullPath(dotGit);

                if (File.Exists(dotGit) is false)
                    continue;

                var line = File.ReadLines(dotGit).FirstOrDefault()?.Trim();

                if (line is null || line.StartsWith("gitdir:", StringComparison.Ordinal) is false)
                    return null;

                var gitDirectory = Path.GetFullPath(line["gitdir:".Length..].Trim(), current.FullName);
                var commonFile = Path.Combine(gitDirectory, "commondir");

                return File.Exists(commonFile) && File.ReadAllText(commonFile).Trim() is { Length: > 0 } common
                    ? Path.GetFullPath(common, gitDirectory)
                    : gitDirectory;
            }
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {
        }

        return null;
    }

    /// <summary>
    /// A path as a key: absolute, <c>/</c> between its parts, no trailing <c>/</c>, and lower-case on Windows, whose paths
    /// ignore case, so <c>D:\Repo\.git</c> and <c>d:/repo/.git</c> are one key. Elsewhere its links are followed, as git
    /// follows them in the path it writes into a worktree's <c>.git</c> file: on macOS, <c>/var</c> is a link to
    /// <c>/private/var</c>, so a clone and its worktrees would otherwise get two keys.
    /// </summary>
    public static string Normalize(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

        if (OperatingSystem.IsWindows() is false)
        {
            full = WithLinksFollowed(full);
        }

        full = full.Replace('\\', '/');

        return OperatingSystem.IsWindows() ? full.ToLowerInvariant() : full;
    }

    /// <summary>
    /// The path with each of its folders that is a link replaced by where the link leads, as far as they exist. Where a
    /// link leads is followed the same way, since its path can pass through another link, as a link to a folder under
    /// macOS's <c>/var</c> does.
    /// </summary>
    private static string WithLinksFollowed(string full, int depth = 0)
    {
        var root = Path.GetPathRoot(full)!;
        var current = root;

        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);

            try
            {
                if (new DirectoryInfo(current) is { Exists: true, LinkTarget: not null } link && link.ResolveLinkTarget(returnFinalTarget: true) is { } target)
                {
                    var targetPath = Path.TrimEndingDirectorySeparator(target.FullName);
                    current = depth < 32 ? WithLinksFollowed(targetPath, depth + 1) : targetPath;
                }
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }

        return current;
    }
}
