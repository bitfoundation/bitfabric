namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// The template's two solution files, which no build validates: a solution item whose path is wrong ships silently.
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public class SolutionFilesTests
{
    /// <summary>Matches a <c>File</c> or <c>Project</c> item's <c>Path</c> attribute in the .slnx.</summary>
    private static readonly Regex slnxItemPath = new(@"<(?:File|Project)\s+Path=""(?<path>[^""]+)""", RegexOptions.Compiled);

    /// <summary>Matches the project path inside a .sln <c>Project("{...}") = "name", "path", "{guid}"</c> line.</summary>
    private static readonly Regex slnProjectPath = new(@"=\s*""[^""]+"",\s*""(?<path>[^""]+\.csproj)"",\s*""\{", RegexOptions.Compiled);

    /// <summary>
    /// Every path either solution file references must exist on disk <b>with exactly the casing it is written in</b>.
    /// Windows and macOS hide a casing mismatch forever - the maintainers' machines and Windows CI resolve
    /// <c>README.MD</c> to <c>README.md</c> happily - while every Linux dev container, Codespace and Rider-on-Linux
    /// user gets a permanently broken solution item. That is exactly how a solution item named <c>README.MD</c> once shipped.
    /// </summary>
    [TestMethod]
    public void EverySolutionFilePath_Should_ExistOnDiskWithExactCasing()
    {
        var templateRoot = TemplateTree.Root;

        List<(string Origin, string Path)> referencedPaths = [];

        foreach (var line in File.ReadLines(Path.Combine(templateRoot, "Boilerplate.slnx")))
        {
            if (slnxItemPath.Match(line) is { Success: true } match)
                referencedPaths.Add(("Boilerplate.slnx", match.Groups["path"].Value.Replace("&amp;", "&")));
        }

        foreach (var rawLine in File.ReadLines(Path.Combine(templateRoot, "Boilerplate.sln")))
        {
            var line = rawLine.Trim();

            if (slnProjectPath.Match(line) is { Success: true } project)
            {
                referencedPaths.Add(("Boilerplate.sln", project.Groups["path"].Value));
                continue;
            }

            // Solution items are written as `path = path`. Requiring both sides to be identical (and free of the
            // `|` that configuration rows like `Debug|Any CPU = Debug|Any CPU` carry, and of the `{` that nested
            // project guid pairs start with) is what distinguishes them from every other `lhs = rhs` line.
            var separator = line.IndexOf('=');
            if (separator <= 0 || line.Contains('|') || line.StartsWith('{'))
                continue;

            var left = line[..separator].Trim();
            var right = line[(separator + 1)..].Trim();

            if (left.Length > 0 && left == right && left.Contains('.'))
                referencedPaths.Add(("Boilerplate.sln", left));
        }

        // Non-vacuity: the two files reference ~26 docs, ~14 root items and ~10 projects each.
        Assert.IsGreaterThan(40, referencedPaths.Count,
            $"Only {referencedPaths.Count} referenced paths were parsed out of the solution files - the parsing above is no longer matching their format.");

        var missing = referencedPaths
            .Where(reference => ExistsWithExactCasing(templateRoot, reference.Path) is false)
            .Select(reference => $"{reference.Origin}: '{reference.Path}'")
            .ToList();

        Assert.IsEmpty(missing,
            "These solution entries do not resolve to a file with that exact casing, so on a case-sensitive file " +
            $"system (Linux dev container, Codespaces) they are dead solution items:{Environment.NewLine}{string.Join(Environment.NewLine, missing)}");
    }

    /// <summary>
    /// True when every segment of <paramref name="relativePath"/> matches an on-disk entry with ordinal (case-exact)
    /// comparison - which is what a case-sensitive file system requires, and what <see cref="File.Exists(string)"/>
    /// on Windows cannot answer.
    /// </summary>
    private static bool ExistsWithExactCasing(string root, string relativePath)
    {
        var current = root;

        foreach (var segment in relativePath.Split('/', '\\'))
        {
            var match = Directory.Exists(current)
                ? Directory.EnumerateFileSystemEntries(current).FirstOrDefault(entry => string.Equals(Path.GetFileName(entry), segment, StringComparison.Ordinal))
                : null;

            if (match is null)
                return false;

            current = match;
        }

        return true;
    }
}
