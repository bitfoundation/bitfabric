using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

/// <summary>A folder or a file that a build, a test run or a tool left behind.</summary>
/// <param name="IsCertain">It is one even where git can't tell.</param>
public sealed record BuildOutput(string Path, bool IsFolder, bool IsCertain = false);

/// <param name="Submodules">The folders of the repository's submodules, or null where git can't tell what is ignored.</param>
/// <param name="GitSaid">Why it can't.</param>
public sealed record BuildOutputs(IReadOnlyList<BuildOutput> Outputs, IReadOnlySet<string>? Submodules, string? GitSaid = null);

/// <param name="Deleted">The outputs it deleted.</param>
/// <param name="Bytes">The size of the files it deleted.</param>
public sealed record BuildOutputDeletion(IReadOnlyList<BuildOutput> Deleted, IReadOnlyList<PathFailure> Failures, long Bytes);

/// <summary>What bit clean deletes, and how. Git decides what can be made again: a file it tracks, or a new one it would add, stays.</summary>
public static class ProjectCleaner
{
    /// <summary>
    /// The folders that builds, test runs and tools write, which go whole. Where git can't tell, one goes only with a file that
    /// matches its pattern beside it, or always when that is empty, or never when it is null.
    /// </summary>
    private static readonly Dictionary<string, string?> folders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bin"] = "*.*proj",
        ["obj"] = "*.*proj",
        ["node_modules"] = "package.json",
        [".gradle"] = "*.gradle*",
        [".vs"] = "",
        ["TestResults"] = "",
        ["AppPackages"] = "",
        ["aspire-output"] = "",
        [".playwright-mcp"] = "",
        [".next"] = "",
        [".nuxt"] = "",
        [".svelte-kit"] = "",
        [".angular"] = "",
        [".parcel-cache"] = "",
        ["__pycache__"] = "",
        [".pytest_cache"] = "",
        [".mypy_cache"] = "",
        [".ruff_cache"] = "",
        [".dart_tool"] = "",
        ["artifacts"] = null,
        [".meteor"] = null,
        ["build"] = null,
        ["dist"] = null,
        ["out"] = null,
        ["target"] = null,
        ["coverage"] = null
    };

    /// <summary>The files builds write next to the project's own: the CSS Sass compiles, the JavaScript TypeScript compiles or a build copies, their source maps, and what Visual Studio and MSBuild leave.</summary>
    private static readonly string[] fileEndings = [".css", ".js", ".map", ".csproj.user", ".proj.Backup.tmp"];

    /// <summary>
    /// The folders and files under <paramref name="root"/> that could be build outputs, looking neither into .git, a folder link
    /// nor another repository or worktree inside it, such as one an AI agent made in .claude/worktrees. The files are only those in
    /// a .NET solution's folder: elsewhere an ignored script can be someone's own.
    /// </summary>
    public static IReadOnlyList<BuildOutput> Find(string root)
    {
        var found = new List<BuildOutput>();
        var repositories = new List<string>();
        var pending = new Stack<(DirectoryInfo Folder, bool InProject)>([(new DirectoryInfo(root), false)]);

        while (pending.TryPop(out var next))
        {
            var (folder, inProject) = next;
            List<FileSystemInfo> entries;

            try
            {
                entries = [.. folder.EnumerateFileSystemInfos()];
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            inProject = inProject || ProjectContext.FindProjectName(folder.FullName) is not null;

            foreach (var entry in entries)
            {
                if (entry.Name.Equals(".git", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (entry is DirectoryInfo directory)
                {
                    if (ProjectContext.IsWorkingTree(directory.FullName))
                    {
                        repositories.Add(directory.FullName);
                        continue;
                    }

                    if (folders.TryGetValue(directory.Name, out var beside))
                    {
                        found.Add(new(directory.FullName, true, beside is "" || (beside is not null && folder.EnumerateFiles(beside).Any())));

                        if (beside is not null)
                            continue;
                    }

                    if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint) is false)
                    {
                        pending.Push((directory, inProject));
                    }
                }
                else if (inProject && fileEndings.Any(ending => entry.Name.EndsWith(ending, StringComparison.OrdinalIgnoreCase)))
                {
                    found.Add(new(entry.FullName, false));
                }
            }
        }

        return [.. found.Where(output => repositories.Any(repository => ProjectProcesses.IsUnder(repository, output.Path)) is false)];
    }

    /// <summary>
    /// The outputs to delete: those git ignores, which leaves out every file it tracks and every new one it would add. In a folder
    /// it ignores as a whole, someone's scratch folder for one, or outside a git repository, only the certain ones. In a repository
    /// where git doesn't answer, none.
    /// </summary>
    public static async Task<BuildOutputs> ChooseAsync(CliServices cli, string root, IReadOnlyList<BuildOutput> found, CancellationToken cancellationToken)
    {
        var (ignored, said) = await IgnoredAsync(cli, root, found.SelectMany(output => new[] { output.Path, Path.GetDirectoryName(output.Path)! }).Append(root), cancellationToken);

        if (ignored is null)
            return new(IsInRepository(root) ? [] : [.. found.Where(output => output.IsCertain)], null, said);

        var chosen = found.Where(output => ignored.Contains(FromRoot(root, output.Path)) && (output.IsCertain || ignored.Contains(FromRoot(root, Path.GetDirectoryName(output.Path)!)) is false)).ToList();
        var whole = chosen.Where(output => output.IsFolder).Select(output => output.Path).ToList();

        return new([.. chosen.Where(output => whole.Any(folder => ProjectProcesses.IsUnder(output.Path, folder)) is false)], ignored.Contains(".") ? null : await SubmodulesAsync(cli, root, cancellationToken));
    }

    /// <summary>Those of the paths that git ignores, relative to the root, or what git said when it can't tell.</summary>
    private static async Task<(IReadOnlySet<string>? Ignored, string? GitSaid)> IgnoredAsync(CliServices cli, string root, IEnumerable<string> paths, CancellationToken cancellationToken)
    {
        var result = await cli.Runner.RunAsync(new ProcessSpec
        {
            FileName = "git",
            Arguments = ["check-ignore", "-z", "--stdin"],
            WorkingDirectory = root,
            StandardInput = string.Join('\0', paths.Select(path => FromRoot(root, path)).Distinct()) + '\0',
            Timeout = TimeSpan.FromMinutes(2)
        }, cancellationToken);

        // check-ignore exits with 1 when it ignores none of them
        return result.NotFound || result.TimedOut || result.ExitCode is not (0 or 1)
            ? (null, GitSaid(result))
            : (result.Output.Split('\0').Select(path => path.Trim('\r', '\n')).ToHashSet(StringComparer.Ordinal), null);
    }

    private static string FromRoot(string root, string path) => Path.GetRelativePath(root, path).Replace('\\', '/');

    /// <summary>Why git didn't answer.</summary>
    public static string GitSaid(ProcessResult result) => result.NotFound ? "git isn't installed" : result.OutputLines.FirstOrDefault()?.Replace("fatal: ", "", StringComparison.Ordinal) ?? "git didn't answer";

    private static async Task<IReadOnlySet<string>?> SubmodulesAsync(CliServices cli, string root, CancellationToken cancellationToken)
    {
        const string submoduleMode = "160000 ";

        var result = await cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = ["ls-files", "--stage", "-z"], WorkingDirectory = root, Quiet = true, Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);

        return result.Succeeded is false ? null : result.Output.Split('\0').Select(line => line.Trim('\r', '\n')).Where(line => line.StartsWith(submoduleMode, StringComparison.Ordinal))
            .Select(line => Path.GetFullPath(line[(line.IndexOf('\t') + 1)..], root)).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public static bool IsInRepository(string folder)
    {
        for (var current = new DirectoryInfo(folder); current is not null; current = current.Parent)
        {
            if (ProjectContext.IsWorkingTree(current.FullName))
                return true;
        }

        return false;
    }

    public static BuildOutputDeletion Delete(IEnumerable<BuildOutput> outputs)
    {
        var deleted = new List<BuildOutput>();
        var failures = new List<PathFailure>();
        var bytes = 0L;

        foreach (var output in outputs)
        {
            if (output.IsFolder)
            {
                var deletion = FolderRemover.Delete(output.Path, null);
                bytes += deletion.Bytes;

                if (deletion.IsGone)
                {
                    deleted.Add(output);
                }
                else
                {
                    failures.AddRange(deletion.Failures.Count > 0 ? deletion.Failures : [new PathFailure(output.Path, "an app is still in it")]);
                }
            }
            else
            {
                try
                {
                    var file = new FileInfo(output.Path);
                    var size = file.Length;
                    file.Attributes &= ~FileAttributes.ReadOnly;
                    file.Delete();
                    bytes += size;
                    deleted.Add(output);
                }
                catch (FileNotFoundException)
                {
                }
                catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
                {
                    failures.Add(new PathFailure(output.Path, exp.Message, FolderRemover.CauseOf(exp, output.Path)));
                }
            }
        }

        return new(deleted, failures, bytes);
    }

    public static string Describe(IReadOnlyCollection<BuildOutput> outputs, int emptyFolders)
    {
        var folders = outputs.Count(output => output.IsFolder);

        return string.Join(", ", new[] { Count(folders, "folder"), Count(outputs.Count - folders, "file"), Count(emptyFolders, "empty folder") }.OfType<string>());

        static string? Count(int count, string what) => count == 0 ? null : $"{count} {what}{(count == 1 ? "" : "s")}";
    }

    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.#} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.#} MB",
        >= 1L << 10 => $"{bytes / (double)(1L << 10):0.#} KB",
        _ => $"{bytes} bytes"
    };

    /// <summary>
    /// Deletes the empty folders under <paramref name="root"/>, which git keeps none of but a submodule's, and says how many. One
    /// that git ignores stays, as in the data folder of a database, which doesn't start without its empty folders.
    /// </summary>
    public static async Task<int> DeleteEmptyFoldersAsync(CliServices cli, string root, IReadOnlySet<string> submodules, CancellationToken cancellationToken)
    {
        // A folder comes after the ones in it
        var empty = new List<string>();
        AddEmpty(new DirectoryInfo(root));

        if (empty.Count == 0 || (await IgnoredAsync(cli, root, empty, cancellationToken)).Ignored is not { } ignored)
            return 0;

        var count = 0;

        foreach (var folder in empty.Where(folder => folder != root && ignored.Contains(FromRoot(root, folder)) is false))
        {
            try
            {
                Directory.Delete(folder);
                count++;
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }

        return count;

        bool AddEmpty(DirectoryInfo folder)
        {
            var isEmpty = true;

            try
            {
                foreach (var entry in folder.EnumerateFileSystemInfos())
                {
                    isEmpty &= entry is DirectoryInfo child && child.Name.Equals(".git", StringComparison.OrdinalIgnoreCase) is false
                        && child.Attributes.HasFlag(FileAttributes.ReparsePoint) is false
                        && ProjectContext.IsWorkingTree(child.FullName) is false
                        && submodules.Contains(child.FullName) is false
                        && AddEmpty(child);
                }
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            if (isEmpty)
            {
                empty.Add(folder.FullName);
            }

            return isEmpty;
        }
    }
}
