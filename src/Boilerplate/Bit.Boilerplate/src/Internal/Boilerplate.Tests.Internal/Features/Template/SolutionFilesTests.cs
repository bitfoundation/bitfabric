namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// The template's solution file, which no build validates: a solution item whose path is wrong ships silently.
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public class SolutionFilesTests
{
    /// <summary>Matches a <c>File</c> or <c>Project</c> item's <c>Path</c> attribute in the .slnx.</summary>
    private static readonly Regex slnxItemPath = new(@"<(?:File|Project)\s+Path=""(?<path>[^""]+)""", RegexOptions.Compiled);

    /// <summary>
    /// Every path the solution file references must exist on disk <b>with exactly the casing it is written in</b>.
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

        // Non-vacuity: the .slnx references ~26 docs, ~14 root items and ~10 projects.
        Assert.IsGreaterThan(40, referencedPaths.Count,
            $"Only {referencedPaths.Count} referenced paths were parsed out of the solution file - the parsing above is no longer matching its format.");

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
