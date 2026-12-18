namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// nuget.org's security scan flags a link to a Windows executable on a host it doesn't know, a false positive that
/// holds the package in validation for days (NuGet/NuGetGallery#11136), so no file the Bit.Boilerplate package ships
/// may carry one.
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public class ExecutableLinkTests
{
    private static readonly string[] ScannedExtensions = [".razor", ".cs", ".html", ".cshtml", ".ts", ".js", ".json", ".md", ".yml", ".xml", ".resx", ".ps1", ".sh", ".bat"];

    private static readonly Regex executableUrlPattern = new(@"https?://[^\s""'<>)\]}\\]+\.(?:exe|msi)\b", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    [TestMethod]
    public void NoShippedFile_Should_LinkToAWindowsExecutable()
    {
        var root = TemplateTree.Root;
        var notShipped = new[] { Path.Combine(root, "src", "Internal"), Path.Combine(root, ".vs") };

        var links = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                             .Where(f => ScannedExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                             .Where(f => notShipped.Any(n => f.StartsWith(n + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) is false)
                             .Where(f => f.Split(Path.DirectorySeparatorChar).Any(s => s is "bin" or "obj" or "node_modules") is false)
                             .SelectMany(f => File.ReadAllLines(f).Select((line, i) => (File: f, Number: i + 1, Line: line)))
                             .SelectMany(l => executableUrlPattern.Matches(l.Line).Select(m => $"{Path.GetRelativePath(root, l.File)}:{l.Number} -> {m.Value}"))
                             .ToList();

        Assert.IsEmpty(links,
            $"A shipped file links to a Windows executable, which nuget.org's scan flags, holding the next Bit.Boilerplate version in validation. " +
            $"Link to a page instead of the file.{Environment.NewLine}{string.Join(Environment.NewLine, links)}");
    }
}
