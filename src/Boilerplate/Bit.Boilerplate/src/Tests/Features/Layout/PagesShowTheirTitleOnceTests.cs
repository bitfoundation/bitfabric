using System.Text.RegularExpressions;

namespace Boilerplate.Tests.Features.Layout;

/// <summary>
/// The header shows the title a page gives <c>AppPageData</c>, so a page that also opens with that title as a heading of
/// its own shows it twice. The sign-in pages are the exception: they have no header, and their heading is their title.
/// </summary>
[TestClass]
public partial class PagesShowTheirTitleOnceTests
{
    [TestMethod, TestCategory("FastTest")]
    public void Pages_Should_LeaveTheirTitleToTheHeader()
    {
        var pages = Path.Combine(GetSolutionRoot(), "src", "Client", "Boilerplate.Client.Core", "Components", "Pages");
        var identityPages = Path.Combine(pages, "Identity") + Path.DirectorySeparatorChar;

        var failures = (from file in Directory.EnumerateFiles(pages, "*.razor", SearchOption.AllDirectories)
                        where file.StartsWith(identityPages, StringComparison.OrdinalIgnoreCase) is false
                        let source = File.ReadAllText(file)
                        let title = PageTitle().Match(source)
                        where title.Success
                        where Regex.IsMatch(source, @"Typography=""BitTypography\.H\d""[^>]*>\s*" + Regex.Escape(title.Groups["title"].Value) + @"\s*<")
                        select $"{Path.GetRelativePath(pages, file)} repeats {title.Groups["title"].Value} as a heading").ToArray();

        Assert.IsEmpty(failures, string.Join(Environment.NewLine, failures));
    }

    [GeneratedRegex(@"<AppPageData\s+Title=""(?<title>[^""]+)""")]
    private static partial Regex PageTitle();

    /// <summary>The folder that holds the solution and its <c>src</c> folder, above the test binaries.</summary>
    private static string GetSolutionRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null &&
               (Directory.Exists(Path.Combine(directory.FullName, "src")) is false ||
                Directory.EnumerateFiles(directory.FullName, "*.sln*").Any() is false))
        {
            directory = directory.Parent;
        }

        if (directory is null)
        {
            Assert.Inconclusive("No solution file with a src folder above the test binaries, so there are no pages to read.");
            return default!;
        }

        return directory.FullName;
    }
}
