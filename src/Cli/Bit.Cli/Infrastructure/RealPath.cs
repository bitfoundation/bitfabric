namespace Bit.Cli.Infrastructure;

public static class RealPath
{
    /// <summary>
    /// The path with every symbolic link and junction in it followed, the way git reports paths, so /tmp on macOS, a link to /private/tmp, is the same folder as git's /private/tmp.
    /// A link's target is followed the same way, since links may be in its folders too, up to a depth that stops a cycle.
    /// </summary>
    public static string Of(string path, int depth = 0)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        var root = Path.GetPathRoot(full) ?? "";
        var real = root;

        foreach (var part in full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            real = Path.Combine(real, part);

            try
            {
                if (new DirectoryInfo(real).ResolveLinkTarget(returnFinalTarget: true) is { } target)
                {
                    var targetPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target.FullName));
                    real = depth < 32 ? Of(targetPath, depth + 1) : targetPath;
                }
            }
            catch (Exception exp) when (exp is IOException or UnauthorizedAccessException)
            {
            }
        }

        return Path.TrimEndingDirectorySeparator(real.Length == 0 ? full : real);
    }
}
