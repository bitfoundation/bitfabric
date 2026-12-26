using System.Xml.Linq;

namespace Boilerplate.Tests.Internal.Features.Template;

/// <summary>
/// <c>AiChatPanelPrompt3</c> was once three sibling <c>&lt;data&gt;</c> elements, one per <c>module</c> branch. Because
/// the branch markers are XML comments, all three were live XML in this tree: ResGen emitted twenty <c>MSB3568</c>
/// warnings and silently kept the first. The fix keeps one <c>&lt;data&gt;</c> and moves the branches down to its
/// <c>&lt;value&gt;</c> children, which is exactly the shape this test pins.
/// </summary>
[TestClass, TestCategory(TestCategories.Template)]
public class ResxDuplicateKeyTests
{
    [TestMethod]
    public void NoResourceFile_Should_DeclareTheSameKeyTwice()
    {
        var failures = new List<string>();
        var filesChecked = 0;

        foreach (var file in ResourceFiles())
        {
            filesChecked++;

            var duplicates = DataElements(file).GroupBy(data => data.Attribute("name")!.Value)
                                               .Where(g => g.Count() > 1)
                                               .Select(g => $"{g.Key} (x{g.Count()})")
                                               .ToArray();

            if (duplicates.Length > 0)
                failures.Add($"{Path.GetFileName(file)}: {string.Join(", ", duplicates)}");
        }

        Assert.IsGreaterThan(10, filesChecked, $"Only {filesChecked} .resx files were found - the scan is not reaching the template's resources.");

        Assert.IsEmpty(failures,
            $"A .resx declares the same key more than once. ResGen answers this with MSB3568 and keeps the FIRST " +
            $"occurrence, so the others are silently discarded. If the intent was one value per template branch, put " +
            $"the branch markers inside a single <data> element, around its <value> children:" +
            $"{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    /// <summary>
    /// The resource families and every locale of each, resolved from disk rather than listed, so a new locale is
    /// covered the day it is added. Shared's parts of <c>AppStrings</c> live in its feature folders, the Workbench's of
    /// <c>WorkbenchStrings</c> next to what shows them, and
    /// <c>ApiStrings</c>' are globbed through <c>src/Server/*</c> because the project directory carries the generated
    /// project's name in every configuration but this one.
    /// </summary>
    private static IEnumerable<string> ResourceFiles()
    {
        var templateRoot = TemplateTree.Root;

        string[] neutralFiles =
        [
            .. SourceFiles(Path.Combine(templateRoot, "src", "Shared"), "*Strings.resx"),
            .. SourceFiles(Path.Combine(templateRoot, "src", "Workbench"), "*Strings.resx"),
            .. SourceFiles(Path.Combine(templateRoot, "src", "Server"), "*Strings.resx"),
            .. SourceFiles(Path.Combine(templateRoot, "src", "LandingPage"), "*Strings.resx")
        ];

        foreach (var neutral in neutralFiles)
        {
            yield return neutral;

            foreach (var locale in Directory.GetFiles(Path.GetDirectoryName(neutral)!, $"{Path.GetFileNameWithoutExtension(neutral)}.*.resx"))
            {
                yield return locale;
            }
        }
    }

    /// <summary>
    /// Without what a build wrote under bin and obj, such as the merged <c>AppStrings</c>.
    /// </summary>
    private static IEnumerable<string> SourceFiles(string folder, string pattern) =>
        Directory.GetFiles(folder, pattern, SearchOption.AllDirectories)
                 .Where(file => Path.GetRelativePath(folder, file).Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj") is false);

    /// <summary>
    /// The real entries only. Every .resx opens with the ResX schema documentation comment, whose example entries an
    /// XML reader skips and a text scan would not.
    /// </summary>
    private static IEnumerable<XElement> DataElements(string file) =>
        XDocument.Load(file).Root!.Elements("data")
                                  .Where(d => d.Attribute("mimetype") is null && d.Attribute("type") is null);
}
