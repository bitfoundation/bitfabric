using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

/// <summary>
/// What a folder holds that isn't its project's own, as git lists it: the files and folders git ignores, and the git working
/// trees inside it, such as the worktrees an AI tool keeps in <c>.claude/worktrees</c>. Empty outside a git repository.
/// </summary>
public sealed class LeftOutPaths
{
    public static LeftOutPaths None { get; } = new("", []);

    private readonly HashSet<string> fullPaths;

    private LeftOutPaths(string folder, IReadOnlyList<string> entries)
    {
        Entries = entries;
        fullPaths = new(entries.Select(entry => Normalized(Path.Combine(folder, entry))), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Relative to the folder, as git writes them: with <c>/</c>, and a folder's with a <c>/</c> at its end.</summary>
    public IReadOnlyList<string> Entries { get; }

    public static async Task<LeftOutPaths> ReadAsync(CliServices cli, string folder, CancellationToken cancellationToken)
    {
        var ignored = await GitAsync(cli, folder, ["ls-files", "--others", "--ignored", "--exclude-standard", "--directory", "--no-empty-directory"], cancellationToken);
        var untracked = await GitAsync(cli, folder, ["ls-files", "--others", "--exclude-standard"], cancellationToken);

        if (ignored.Succeeded is false || untracked.Succeeded is false)
            return None;

        // git lists a working tree inside the folder as that folder alone, and every other file it doesn't track one by one
        return new(folder, [.. ignored.OutputLines.Select(line => line.Trim()).Where(line => line.Length > 0)
            .Concat(untracked.OutputLines.Select(line => line.Trim()).Where(line => line.EndsWith('/')))
            .Distinct(StringComparer.Ordinal)]);
    }

    /// <summary>Whether a file or folder is one of <see cref="Entries"/>. A path inside one of its folders isn't.</summary>
    public bool Contains(string path) => fullPaths.Contains(Normalized(path));

    private static string Normalized(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static Task<ProcessResult> GitAsync(CliServices cli, string folder, string[] arguments, CancellationToken cancellationToken) =>
        cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = folder, Timeout = TimeSpan.FromMinutes(1) }, cancellationToken);
}
