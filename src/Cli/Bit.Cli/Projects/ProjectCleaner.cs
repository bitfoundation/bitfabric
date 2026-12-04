using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

/// <summary>A folder or a file that a build, a test run or a tool left in the project's folder.</summary>
public sealed record BuildOutput(string Path, bool IsFolder);

/// <param name="Deleted">The outputs it deleted.</param>
/// <param name="Bytes">The size of the files it deleted.</param>
public sealed record BuildOutputDeletion(IReadOnlyList<BuildOutput> Deleted, IReadOnlyList<PathFailure> Failures, long Bytes);

/// <summary>What bit clean deletes, and how. Git decides what is the project's own: a file it tracks, or a new one it would add, stays.</summary>
public static class ProjectCleaner
{
    /// <summary>The folders that builds, test runs and tools write, which go whole.</summary>
    public static readonly IReadOnlySet<string> Folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", "node_modules", ".vs", "TestResults", "AppPackages", "artifacts", "aspire-output", ".meteor", ".playwright-mcp"
    };

    /// <summary>The files builds write next to the project's own: the CSS Sass compiles, the JavaScript TypeScript compiles or a build copies, their source maps, and what Visual Studio and MSBuild leave.</summary>
    private static readonly string[] fileEndings = [".css", ".js", ".map", ".csproj.user", ".proj.Backup.tmp"];

    /// <summary>
    /// The folders and files under <paramref name="root"/> that could be build outputs, looking neither into .git, a folder link,
    /// a folder it found nor another repository or worktree inside it, such as one an AI agent made in .claude/worktrees.
    /// </summary>
    public static IReadOnlyList<BuildOutput> Find(string root)
    {
        var found = new List<BuildOutput>();
        var pending = new Stack<DirectoryInfo>([new DirectoryInfo(root)]);

        while (pending.TryPop(out var folder))
        {
            List<FileSystemInfo> entries;

            try
            {
                entries = [.. folder.EnumerateFileSystemInfos()];
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                if (entry.Name.Equals(".git", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (entry is DirectoryInfo directory)
                {
                    if (Folders.Contains(directory.Name))
                    {
                        found.Add(new(directory.FullName, true));
                    }
                    else if (directory.Attributes.HasFlag(FileAttributes.ReparsePoint) is false && Path.Exists(Path.Combine(directory.FullName, ".git")) is false)
                    {
                        pending.Push(directory);
                    }
                }
                else if (fileEndings.Any(ending => entry.Name.EndsWith(ending, StringComparison.OrdinalIgnoreCase)))
                {
                    found.Add(new(entry.FullName, false));
                }
            }
        }

        return found;
    }

    /// <summary>
    /// The outputs git ignores, which leaves out every file it tracks and every new one it would add. Null when git can't tell,
    /// as outside a git repository, with what git said.
    /// </summary>
    public static async Task<(IReadOnlyList<BuildOutput>? Ignored, string? GitSaid)> IgnoredAsync(CliServices cli, string root, IReadOnlyList<BuildOutput> outputs, CancellationToken cancellationToken)
    {
        if (outputs.Count == 0)
            return ([], null);

        var byPath = outputs.ToDictionary(output => Path.GetRelativePath(root, output.Path).Replace('\\', '/'), StringComparer.Ordinal);

        var result = await cli.Runner.RunAsync(new ProcessSpec
        {
            FileName = "git",
            Arguments = ["check-ignore", "-z", "--stdin"],
            WorkingDirectory = root,
            StandardInput = string.Join('\0', byPath.Keys) + '\0',
            Timeout = TimeSpan.FromMinutes(2)
        }, cancellationToken);

        // check-ignore exits with 1 when it ignores none of them
        if (result.NotFound || result.TimedOut || result.ExitCode is not (0 or 1))
            return (null, result.NotFound ? "git isn't installed" : result.OutputLines.FirstOrDefault()?.Replace("fatal: ", "", StringComparison.Ordinal));

        return ([.. result.Output.Split('\0').Select(path => path.Trim('\r', '\n')).Where(byPath.ContainsKey).Select(path => byPath[path])], null);
    }

    /// <summary>Deletes the outputs, then each folder under <paramref name="root"/> that this leaves empty.</summary>
    public static BuildOutputDeletion Delete(string root, IEnumerable<BuildOutput> outputs)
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
                    failures.Add(new PathFailure(output.Path, exp.Message));
                }
            }
        }

        DeleteEmptiedFolders(root, deleted);

        return new(deleted, failures, bytes);
    }

    public static string Describe(IReadOnlyCollection<BuildOutput> outputs)
    {
        var folders = outputs.Count(output => output.IsFolder);
        var files = outputs.Count - folders;

        return (folders, files) switch
        {
            (0, 0) => "nothing to delete",
            (_, 0) => Count(folders, "folder"),
            (0, _) => Count(files, "file"),
            _ => $"{Count(folders, "folder")} and {Count(files, "file")}"
        };

        static string Count(int count, string what) => $"{count} {what}{(count == 1 ? "" : "s")}";
    }

    public static string Size(long bytes) => bytes switch
    {
        >= 1L << 30 => $"{bytes / (double)(1L << 30):0.#} GB",
        >= 1L << 20 => $"{bytes / (double)(1L << 20):0.#} MB",
        >= 1L << 10 => $"{bytes / (double)(1L << 10):0.#} KB",
        _ => $"{bytes} bytes"
    };

    private static void DeleteEmptiedFolders(string root, IEnumerable<BuildOutput> deleted)
    {
        var top = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));

        foreach (var parent in deleted.Select(output => Path.GetDirectoryName(output.Path)).OfType<string>().Distinct().OrderByDescending(path => path.Length))
        {
            for (var folder = parent; folder.Length > top.Length && folder.StartsWith(top, StringComparison.OrdinalIgnoreCase); folder = Path.GetDirectoryName(folder)!)
            {
                try
                {
                    if (Directory.Exists(folder) is false || Directory.EnumerateFileSystemEntries(folder).Any())
                        break;

                    Directory.Delete(folder);
                }
                catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
                {
                    break;
                }
            }
        }
    }
}
