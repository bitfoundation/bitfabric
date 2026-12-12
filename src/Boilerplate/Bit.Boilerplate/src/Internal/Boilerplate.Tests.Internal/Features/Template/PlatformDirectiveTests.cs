//-:cnd:noEmit
namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.Template)]
public class PlatformDirectiveTests
{
    private static readonly Regex platformDirective = new(@"^\s*#(if|elif)\b.*\b(Android|iOS|Windows|Mac|Linux)\b", RegexOptions.Compiled);

    [TestMethod]
    public void EveryPlatformDirective_Should_BeHiddenFromTheTemplateEngine()
    {
        var templateRoot = TemplateTree.Root;

        var separator = Path.DirectorySeparatorChar;

        var exposed = Directory.EnumerateFiles(Path.Combine(templateRoot, "src"), "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".razor", StringComparison.Ordinal))
            .Where(path => path.Contains($"{separator}bin{separator}") is false && path.Contains($"{separator}obj{separator}") is false)
            .SelectMany(path => ExposedPlatformDirectives(templateRoot, path))
            .ToArray();

        Assert.IsEmpty(exposed,
            $"These platform directives are read by the template engine, which can drop them from a generated project, " +
            $"and with them the platform's code. Turn the engine's conditional processing off around each, as the other platform blocks do: {string.Join(", ", exposed)}");
    }

    private static IEnumerable<string> ExposedPlatformDirectives(string templateRoot, string path)
    {
        var processed = true;
        var lineNumber = 0;

        foreach (var line in File.ReadLines(path))
        {
            lineNumber++;

            if (line.Contains("-:cnd", StringComparison.Ordinal))
            {
                processed = false;
            }
            else if (line.Contains("+:cnd", StringComparison.Ordinal))
            {
                processed = true;
            }
            else if (processed && platformDirective.IsMatch(line))
            {
                yield return $"{Path.GetRelativePath(templateRoot, path)}:{lineNumber}";
            }
        }
    }
}
