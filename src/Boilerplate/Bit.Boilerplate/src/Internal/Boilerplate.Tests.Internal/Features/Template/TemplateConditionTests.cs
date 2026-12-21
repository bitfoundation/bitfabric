//-:cnd:noEmit
namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.Template)]
public class TemplateConditionTests
{
    private static readonly Regex condition = new(@"#(if|elif|elseif)\b(?<condition>.*)", RegexOptions.Compiled);

    private static readonly Regex groupAfterOperator = new(@"(&&|\|\|)\s*!?\s*\(", RegexOptions.Compiled);

    private static readonly string[] skippedFolders = ["bin", "obj", "node_modules", ".git", ".vs", "TestResults"];

    /// <summary>
    /// The template engine reads a parenthesized group that follows <c>&amp;&amp;</c> or <c>||</c> as if it had no parentheses:
    /// <c>multitenant == true &amp;&amp; (module == "Admin" || module == "Sales")</c> keeps its block in a Sales project made
    /// without multi-tenancy. A group that opens the condition is read correctly.
    /// Reported as https://github.com/dotnet/templating/issues/10593.
    /// </summary>
    [TestMethod]
    public void EveryTemplateCondition_Should_OpenWithItsGroup()
    {
        var templateRoot = TemplateTree.Root;

        var misread = Directory.EnumerateFiles(templateRoot, "*", SearchOption.AllDirectories)
            .Where(path => Path.GetRelativePath(templateRoot, path).Split(Path.DirectorySeparatorChar).Any(skippedFolders.Contains) is false)
            .SelectMany(path => GroupsAfterAnOperator(templateRoot, path))
            .ToArray();

        Assert.IsEmpty(misread,
            $"The template engine reads a group after && or || as if it had no parentheses. Put the group first, " +
            $"(module == \"Admin\" || module == \"Sales\") && multitenant == true, or nest a second #if: {string.Join(", ", misread)}");
    }

    private static IEnumerable<string> GroupsAfterAnOperator(string templateRoot, string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

        if (IsText(stream) is false)
            yield break;

        using var reader = new StreamReader(stream);
        var processed = true;
        var lineNumber = 0;

        while (reader.ReadLine() is { } line)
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
            else if (processed && condition.Match(line) is { Success: true } match && groupAfterOperator.IsMatch(match.Groups["condition"].Value))
            {
                yield return $"{Path.GetRelativePath(templateRoot, path)}:{lineNumber}";
            }
        }
    }

    private static bool IsText(FileStream stream)
    {
        var buffer = new byte[8000];
        var read = stream.Read(buffer, 0, buffer.Length);
        stream.Position = 0;
        return Array.IndexOf(buffer, (byte)0, 0, read) < 0;
    }
}
