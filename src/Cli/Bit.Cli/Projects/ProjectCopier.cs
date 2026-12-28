using System.Text.RegularExpressions;
using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

/// <param name="Path">Its path in the project's folder, with forward slashes.</param>
public sealed record ProjectFile(string Path, bool IsTracked, bool IsExecutable);

/// <param name="HaveChanges">Some of them aren't committed as they are on the disk.</param>
/// <param name="GitSaid">Why git named none of them.</param>
public sealed record ProjectFiles(IReadOnlyList<ProjectFile> Files, bool HaveChanges, string? GitSaid = null);

/// <summary>What bit copy takes along from a project, and how.</summary>
public static partial class ProjectCopier
{
    /// <summary>
    /// The project's own files that are on the disk: those git tracks and the new ones it doesn't ignore, but neither the app
    /// certificates, which each project has its own of, nor a submodule or another repository inside the project.
    /// </summary>
    public static async Task<ProjectFiles> FindAsync(CliServices cli, string project, CancellationToken cancellationToken)
    {
        var list = await Git("ls-files", "-z", "--cached", "--others", "--exclude-standard", "--stage");

        if (list.Succeeded is false)
            return new([], false, list.NotFound ? "git isn't installed" : list.OutputLines.FirstOrDefault()?.Replace("fatal: ", "", StringComparison.Ordinal) ?? "git didn't answer");

        var files = list.Output.Split('\0').Select(entry => entry.Trim('\r', '\n')).Where(entry => entry is not ("" or [.., '/'])).Select(Read)
            .Where(file => AppCertificate().IsMatch(file.Path) is false && File.Exists(Path.Combine(project, file.Path)))
            .DistinctBy(file => file.Path).ToList();

        if (files.Count == 0)
            return new([], false, "it has none of the project's files");

        var status = await Git("status", "--porcelain", "--", ".");

        return new(files, status.Succeeded && string.IsNullOrWhiteSpace(status.Output) is false);

        // "100644 <blob> 0<tab><path>" for a file git tracks, and the path alone for a new one
        static ProjectFile Read(string entry) => TrackedFile().Match(entry) is { Success: true } tracked
            ? new(entry[tracked.Length..], true, tracked.Groups["mode"].Value is "100755")
            : new(entry, false, false);

        Task<ProcessResult> Git(params string[] arguments) => cli.Runner.RunAsync(new ProcessSpec { FileName = "git", Arguments = arguments, WorkingDirectory = project, Quiet = true, Timeout = TimeSpan.FromMinutes(2) }, cancellationToken);
    }

    /// <summary>Copies the files with the new name in their paths and their text, and the copy's own values.</summary>
    public static void Copy(IEnumerable<ProjectFile> files, string from, string to, ProjectRenamer renamer, CopiedValues values, CancellationToken cancellationToken)
    {
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var source = Path.Combine(from, file.Path);
            var target = Path.Combine(to, NewPath(file, renamer));
            var bytes = File.ReadAllBytes(source);

            if (ProjectRenamer.IsBinary(source) is false && renamer.Replace(bytes, text => values.Renew(source, text)) is { } renamed)
            {
                bytes = renamed;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };

            if (OperatingSystem.IsLinux() || OperatingSystem.IsMacOS())
            {
                // git can hold a script as executable that isn't on the disk, as on one shared with Windows
                options.UnixCreateMode = File.GetUnixFileMode(source) | (file.IsExecutable ? UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute : UnixFileMode.None);
            }

            using var copy = new FileStream(target, options);
            copy.Write(bytes);
        }
    }

    public static string NewPath(ProjectFile file, ProjectRenamer renamer) => string.Join('/', file.Path.Split('/').Select(renamer.Replace));

    [GeneratedRegex(@"^(?<mode>\d{6}) [0-9a-f]+ \d\t")]
    private static partial Regex TrackedFile();

    [GeneratedRegex(@"(^|/)AppCertificate(\.[^/]+)?\.(crt|key)$")]
    private static partial Regex AppCertificate();
}
