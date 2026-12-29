using Bit.Cli.Infrastructure;

namespace Bit.Cli.Projects;

/// <param name="Unfinished">The time ran out before every file and folder was tried.</param>
public sealed record FolderDeletion(IReadOnlyList<PathFailure> Failures, bool OnlyEmptyFoldersLeft, bool Unfinished)
{
    public bool IsGone => Failures.Count == 0 && OnlyEmptyFoldersLeft is false && Unfinished is false;

    /// <summary>The size of the files it deleted.</summary>
    public long Bytes { get; init; }
}

public static class FolderRemover
{
    public static (IReadOnlyList<PathFailure> Failures, bool OnlyEmptyFoldersLeft) Delete(string folder)
    {
        var deletion = Delete(folder, null);
        return (deletion.Failures, deletion.OnlyEmptyFoldersLeft);
    }

    /// <summary>Deletes the folder, and stops where it got to once the deadline is over or it's canceled.</summary>
    public static FolderDeletion Delete(string folder, Deadline? deadline, CancellationToken cancellationToken = default)
    {
        var failures = new List<PathFailure>();
        var root = new DirectoryInfo(folder);
        var unfinished = false;
        var bytes = 0L;

        if (root.Exists && root.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            TryDelete(root, failures, ref bytes);
        }
        else
        {
            DeleteTree(root, failures, deadline, ref unfinished, ref bytes, cancellationToken);
        }

        if (Directory.Exists(folder) is false)
            return new([], false, false) { Bytes = bytes };

        if (unfinished)
            return new(failures, false, true) { Bytes = bytes };

        return HasFiles(folder) || failures.Any(failure => failure.Cause is FailureCause.NoRights) ? new(failures, false, false) { Bytes = bytes } : new([], true, false) { Bytes = bytes };
    }

    private static void DeleteTree(DirectoryInfo folder, List<PathFailure> failures, Deadline? deadline, ref bool unfinished, ref long bytes, CancellationToken cancellationToken)
    {
        var before = failures.Count;
        List<FileSystemInfo> entries;

        try
        {
            ClearReadOnly(folder);
            entries = [.. folder.EnumerateFileSystemInfos()];
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            failures.Add(new PathFailure(folder.FullName, exp.Message, exp is UnauthorizedAccessException ? FailureCause.NoRights : FailureCause.Unknown));
            return;
        }

        foreach (var entry in entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (unfinished || deadline?.IsOver is true)
            {
                unfinished = true;
                return;
            }

            if (entry is DirectoryInfo directory && directory.Attributes.HasFlag(FileAttributes.ReparsePoint) is false)
            {
                DeleteTree(directory, failures, deadline, ref unfinished, ref bytes, cancellationToken);
            }
            else
            {
                TryDelete(entry, failures, ref bytes);
            }
        }

        if (unfinished)
            return;

        if (failures.Count == before)
        {
            TryDelete(folder, failures, ref bytes);
        }
    }

    private static void TryDelete(FileSystemInfo entry, List<PathFailure> failures, ref long bytes)
    {
        try
        {
            var size = entry is FileInfo file && file.Attributes.HasFlag(FileAttributes.ReparsePoint) is false ? file.Length : 0;
            ClearReadOnly(entry);
            Delete(entry);
            bytes += size;
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            failures.Add(new PathFailure(entry.FullName, exp.Message, CauseOf(exp, entry.FullName)));
        }
    }

    internal static FailureCause CauseOf(Exception exp, string path)
    {
        if (OperatingSystem.IsWindows())
            return DeleteProbe.Check(path);

        return exp is UnauthorizedAccessException ? FailureCause.NoRights : FailureCause.Unknown;
    }

    internal static string ExtendedPath(string path)
    {
        return OperatingSystem.IsWindows() is false || path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal) ? path
            : path.StartsWith(@"\\", StringComparison.Ordinal) ? $@"\\?\UNC\{path[2..]}"
            : $@"\\?\{path}";
    }

    private static void Delete(FileSystemInfo entry)
    {
        var path = ExtendedPath(entry.FullName);

        if (entry is DirectoryInfo)
        {
            Directory.Delete(path);
        }
        else
        {
            File.Delete(path);
        }
    }

    private static void ClearReadOnly(FileSystemInfo entry)
    {
        var attributes = entry.Attributes;

        if (attributes.HasFlag(FileAttributes.ReadOnly) && attributes.HasFlag(FileAttributes.ReparsePoint) is false)
        {
            entry.Attributes = attributes & ~FileAttributes.ReadOnly;
        }
    }

    /// <summary>Whether a file is left in the folder, or may be, where the account can't look.</summary>
    public static bool HasFiles(string folder)
    {
        try
        {
            return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Any();
        }
        catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
        {
            return true;
        }
    }
}
